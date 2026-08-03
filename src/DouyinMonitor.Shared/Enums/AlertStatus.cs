namespace DouyinMonitor.Shared.Enums;

/// <summary>
/// Alert state machine states as defined in the technical design document.
/// </summary>
public enum AlertStatus
{
    /// <summary>Normal monitoring, no alert.</summary>
    Idle,

    /// <summary>Single-frame detection triggered suspicion.</summary>
    Suspicious,

    /// <summary>Confirmed after N consecutive frames.</summary>
    Confirmed,

    /// <summary>Transitioning to alert.</summary>
    Alerting,

    /// <summary>Alert event enqueued for push.</summary>
    Pushing,

    /// <summary>Push succeeded.</summary>
    Pushed,

    /// <summary>Push is being retried.</summary>
    Retrying,

    /// <summary>All retry attempts failed.</summary>
    Failed,

    /// <summary>Waiting for user to resolve the popup.</summary>
    Waiting,

    /// <summary>Popup disappeared, cooling down.</summary>
    Resolved
}
