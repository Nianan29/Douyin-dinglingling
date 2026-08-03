using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Enums;
using SessionState = DouyinMonitor.Shared.DTOs.MonitorSession;

namespace DouyinMonitor.Core;

/// <summary>
/// Represents a single monitoring session for one target window.
/// </summary>
public interface IMonitorSession
{
    SessionState Session { get; }
    Task StartAsync(CancellationToken ct);
    void UpdateAlertStatus(AlertStatus status);
    void Stop();
}
