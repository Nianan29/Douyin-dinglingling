using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Interface for a notification push channel.
/// </summary>
public interface IPushChannel
{
    string Name { get; }
    int Priority { get; }
    bool IsEnabled { get; }
    Task<bool> SendAsync(AlertEvent alertEvent, CancellationToken ct);
}
