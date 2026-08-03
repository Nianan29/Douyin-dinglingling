using DouyinMonitor.Shared.Enums;

namespace DouyinMonitor.Shared.DTOs;

/// <summary>
/// Represents a single monitoring session for one target window.
/// </summary>
public class MonitorSession
{
    public string SessionId { get; set; } = Guid.NewGuid().ToString("N");
    public WindowInfo? TargetWindow { get; set; }
    public AlertStatus CurrentAlertStatus { get; set; } = AlertStatus.Idle;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public long TotalFramesCaptured { get; set; }
    public long TotalAlertsTriggered { get; set; }
    public DateTime? LastAlertAt { get; set; }
    public bool IsActive { get; set; } = true;
    public string? LastErrorCode { get; set; }
}
