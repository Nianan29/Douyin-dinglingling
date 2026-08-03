using DouyinMonitor.LogService;

namespace DouyinMonitor.UI.Services;

/// <summary>
/// Continuous audible alert that beeps until explicitly stopped.
/// Runs on a background thread so it never blocks the UI.
/// </summary>
public class AlertSoundService : IDisposable
{
    private readonly ILogManager _log;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private bool _disposed;

    public bool IsPlaying { get; private set; }

    public AlertSoundService(ILogManager log)
    {
        _log = log;
    }

    /// <summary>
    /// Start continuous beeping on a background thread.
    /// Idempotent — if already playing, does nothing.
    /// </summary>
    public void Start()
    {
        if (_disposed || IsPlaying) return;

        lock (this)
        {
            if (IsPlaying) return;
            IsPlaying = true;
            _cts = new CancellationTokenSource();
            _loopTask = Task.Run(() => BeepLoop(_cts.Token));
        }
    }

    /// <summary>
    /// Stop beeping.
    /// </summary>
    public void Stop()
    {
        if (!IsPlaying) return;

        lock (this)
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            _cts?.Cancel();
        }
    }

    private void BeepLoop(CancellationToken ct)
    {
        // Alternate between two tones for an urgent alarm feel:
        // 1000Hz × 200ms → pause 150ms → 800Hz × 200ms → pause 150ms → repeat
        try
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    Console.Beep(1000, 200);
                }
                catch
                {
                    // Console.Beep may not be available on some systems
                }

                if (ct.IsCancellationRequested) break;
                ct.WaitHandle.WaitOne(150);

                try
                {
                    Console.Beep(800, 200);
                }
                catch { }

                if (ct.IsCancellationRequested) break;
                ct.WaitHandle.WaitOne(150);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal stop
        }
        catch (Exception ex)
        {
            _log.Warn("AlertSound", $"Beep loop error: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
