using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Manages push channels and the push worker lifecycle.
/// </summary>
public class PushService : IDisposable
{
    private readonly AlertQueue _alertQueue;
    private readonly PushWorker _pushWorker;
    private readonly ILogManager _log;
    private readonly List<IPushChannel> _channels = new();
    private Task? _workerTask;
    private bool _disposed;

    public AlertQueue Queue => _alertQueue;
    public IReadOnlyList<IPushChannel> Channels => _channels;

    public PushService(AppConfig config, ILogManager log)
    {
        _log = log;

        // Create channels from config
        foreach (var chConfig in config.Push.Channels.Where(c => c.Enabled))
        {
            IPushChannel? channel = chConfig.Type.ToLowerInvariant() switch
            {
                "wecom_bot" => new WeComBotChannel(chConfig.WebhookUrl ?? "", chConfig.Priority, chConfig.Enabled),
                "serverchan" => new ServerChanChannel(chConfig.SendKey ?? "", chConfig.Priority, chConfig.Enabled),
                "bark" => new BarkChannel(chConfig.SendKey ?? "", chConfig.Priority, chConfig.Enabled),
                "webhook" => new CustomWebhookChannel(chConfig.Name, chConfig.Url ?? "",
                    chConfig.Method ?? "POST", chConfig.Headers, chConfig.Priority, chConfig.Enabled),
                "aliyun_vms" => new AliyunVmsChannel(
                    accessKeyId: chConfig.AccessKeyId ?? "",
                    accessKeySecret: chConfig.AccessKeySecret ?? "",
                    calledShowNumber: chConfig.CalledShowNumber ?? "",
                    calledNumber: chConfig.CalledNumber ?? "",
                    ttsCode: chConfig.TtsCode ?? "",
                    ttsParamTemplate: chConfig.TtsParam,
                    priority: chConfig.Priority,
                    enabled: chConfig.Enabled,
                    log: log),
                _ => null
            };

            if (channel != null)
                _channels.Add(channel);
        }

        _alertQueue = new AlertQueue(config.Alert.QueueCapacity);

        _pushWorker = new PushWorker(_alertQueue, _channels, log,
            config.Alert.MaxRetries,
            config.Alert.RetryIntervalsMs.ToArray());

        _pushWorker.PushSucceeded += OnPushSucceeded;
        _pushWorker.PushFailed += OnPushFailed;
    }

    public Task StartAsync(CancellationToken ct = default)
    {
        _workerTask = _pushWorker.StartAsync(ct);
        _log.Info("PushService", "Push service started");
        return Task.CompletedTask;
    }

    public Task EnqueueAlertAsync(AlertEvent alert, CancellationToken ct = default)
    {
        var queued = _alertQueue.Enqueue(alert);
        if (!queued)
            _log.Warn("PushService", "Alert dropped: queue closed", errorCode: "E_PSH_003");
        return Task.CompletedTask;
    }

    private void OnPushSucceeded(object? sender, AlertEvent alert)
    {
        _log.Info("PushService", $"Alert {alert.AlertId} pushed successfully",
            traceId: alert.TraceId);
    }

    private void OnPushFailed(object? sender, (AlertEvent Alert, string Reason) args)
    {
        _log.Error("PushService", $"Alert {args.Alert.AlertId} push failed: {args.Reason}",
            errorCode: "E_PSH_001", traceId: args.Alert.TraceId);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        // Unsubscribe BEFORE stopping to prevent late callbacks after disposal
        _pushWorker.PushSucceeded -= OnPushSucceeded;
        _pushWorker.PushFailed -= OnPushFailed;
        _pushWorker.Stop();

        // Best-effort wait for the dispatch loop to drain so in-flight HTTP
        // requests aren't yanked when channels are disposed below.
        try { _pushWorker.WaitForCompletionAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult(); }
        catch { /* shutdown is best-effort */ }

        foreach (var channel in _channels)
            (channel as IDisposable)?.Dispose();
        _channels.Clear();
    }
}
