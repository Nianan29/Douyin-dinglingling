namespace DouyinMonitor.Shared.Enums;

/// <summary>
/// Structured error codes for diagnostics and troubleshooting.
/// Format: E_{MODULE}_{CODE}
/// </summary>
public enum ErrorCode
{
    // ---- System ----
    /// <summary>Unhandled fatal exception.</summary>
    E_SYS_001,

    // ---- Capture Engine ----
    /// <summary>Target window lost (handle invalid).</summary>
    E_CAP_001,
    /// <summary>All capture backends failed.</summary>
    E_CAP_002,
    /// <summary>WGC failed, degraded to DXGI.</summary>
    E_CAP_003,
    /// <summary>Bitmap object pool exhausted.</summary>
    E_CAP_004,
    /// <summary>GDI object count exceeded limit.</summary>
    E_CAP_005,

    // ---- Recognition Engine ----
    /// <summary>OCR engine initialization failed.</summary>
    E_REC_001,
    /// <summary>Single frame recognition timeout (&gt;500ms).</summary>
    E_REC_002,
    /// <summary>Template match threshold too low, excessive false matches.</summary>
    E_REC_003,

    // ---- Alert Engine ----
    /// <summary>Alert suppressed during cooldown period.</summary>
    E_ALT_001,

    // ---- Push Service ----
    /// <summary>All push channels failed.</summary>
    E_PSH_001,
    /// <summary>Push channel degraded (primary → secondary).</summary>
    E_PSH_002,
    /// <summary>Push message queue overflow.</summary>
    E_PSH_003,

    // ---- Config Service ----
    /// <summary>Config file parse failed.</summary>
    E_CFG_001,
    /// <summary>Config version incompatible.</summary>
    E_CFG_002,
    /// <summary>Config key missing, using default.</summary>
    E_CFG_003,

    // ---- WatchDog ----
    /// <summary>Capture thread heartbeat timeout.</summary>
    E_WDG_001,
    /// <summary>OCR thread heartbeat timeout.</summary>
    E_WDG_002,
    /// <summary>CPU circuit breaker triggered (&gt;80% for 60s).</summary>
    E_WDG_003,
    /// <summary>Memory exceeded threshold (&gt;500MB).</summary>
    E_WDG_004,
}
