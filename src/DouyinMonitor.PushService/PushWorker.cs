using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Background worker that consumes the alert queue and dispatches to push channels.
/// Each alert is processed concurrently in its own task so a slow/failing channel
/// for one alert does not block subsequent alerts (avoids head-of-line blocking).
/// Per-alert: retries with increasing intervals: 10s → 30s → 60s.
/// </summary>
public class PushWorker
{
    private readonly AlertQueue _queue;
    private readonly List<IPushChannel> _channels;
    private readonly ILogManager _log;
    private readonly int _maxRetries;
    private readonly int[] _retryIntervalsMs;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    public event EventHandler<AlertEvent>? PushSucceeded;
    public event EventHandler<(AlertEvent Alert, string Reason)>? PushFailed;

    public PushWorker(AlertQueue queue, List<IPushChannel> channels, ILogManager log,
        int maxRetries = 3, int[]? retryIntervalsMs = null)
    {
        _queue = queue;
        _channels = channels.OrderBy(c => c.Priority).Where(c => c.IsEnabled).ToList();
        _log = log;
        _maxRetries = maxRetries;
        _retryIntervalsMs = retryIntervalsMs ?? new[] { 10_000, 30_000, 60_000 };

        _log.Info("PushWorker", $"Initialized with {_channels.Count} channels: " +
            string.Join(", ", _channels.Select(c => $"{c.Name}(P{c.Priority})")));
    }

    public Task StartAsync(CancellationToken ct = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // Fire-and-forget: the dispatch loop runs indefinitely on a background thread.
        _loopTask = Task.Run(() => RunLoop(_cts.Token), _cts.Token);
        _log.Info("PushWorker", "Push worker started");
        return Task.CompletedTask;
    }

    public void Stop()
    {
        _cts?.Cancel();
    }

    /// <summary>Wait for the dispatch loop to drain (best-effort, time-boxed).</summary>
    public async Task WaitForCompletionAsync(TimeSpan timeout)
    {
        if (_loopTask is null) return;
        try { await _loopTask.WaitAsync(timeout); }
        catch { /* ignore — best effort */ }
    }

    private async Task RunLoop(CancellationToken ct)
    {
        _log.Info("PushWorker", "Push dispatch loop started");

        try
        {
            await foreach (var alert in _queue.Reader.ReadAllAsync(ct))
            {
                // Fire-and-forget per alert. A slow retry chain on alert A
                // must not block alerts B/C/D from being dispatched.
                _ = ProcessAlertSafe(alert, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }

        _log.Info("PushWorker", "Push dispatch loop stopped");
    }

    private async Task ProcessAlertSafe(AlertEvent alert, CancellationToken ct)
    {
        try
        {
            await ProcessAlert(alert, ct);
        }
        catch (OperationCanceledException) { /* shutdown */ }
        catch (Exception ex)
        {
            _log.Error("PushWorker",
                $"Unhandled exception while pushing alert: {ex.Message}",
                errorCode: "E_PSH_001", traceId: alert.TraceId, exception: ex);
        }
    }

    private async Task ProcessAlert(AlertEvent alert, CancellationToken ct)
    {
        for (int attempt = 0; attempt < _maxRetries; attempt++)
        {
            foreach (var channel in _channels)
            {
                try
                {
                    var success = await channel.SendAsync(alert, ct);
                    if (success)
                    {
                        _log.Info("PushWorker",
                            $"Push succeeded via {channel.Name} (attempt {attempt + 1})",
                            traceId: alert.TraceId);

                        alert.RetryCount = attempt;
                        PushSucceeded?.Invoke(this, alert);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    _log.Warn("PushWorker",
                        $"Channel {channel.Name} failed: {ex.Message}",
                        traceId: alert.TraceId);
                }
            }

            // All channels failed this attempt
            if (attempt < _maxRetries - 1)
            {
                var delay = _retryIntervalsMs[Math.Min(attempt, _retryIntervalsMs.Length - 1)];
                _log.Warn("PushWorker",
                    $"All channels failed (attempt {attempt + 1}/{_maxRetries}), retrying in {delay}ms",
                    errorCode: "E_PSH_002", traceId: alert.TraceId);

                await Task.Delay(delay, ct);
            }
        }

        // All retries exhausted
        alert.RetryCount = _maxRetries;
        _log.Error("PushWorker", "All push channels exhausted",
            errorCode: "E_PSH_001", traceId: alert.TraceId);

        PushFailed?.Invoke(this, (alert, "All channels failed after max retries"));
    }
}
