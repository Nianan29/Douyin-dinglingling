namespace DouyinMonitor.Shared.Enums;

/// <summary>
/// Screenshot capture backend types, ordered by preference.
/// </summary>
public enum CaptureBackend
{
    /// <summary>Auto-select best available backend.</summary>
    Auto,

    /// <summary>Windows Graphics Capture (Win10 1903+). Best option.</summary>
    WGC,

    /// <summary>DXGI Desktop Duplication. High performance, may need admin.</summary>
    DXGI,

    /// <summary>PrintWindow API. Compatible with older systems.</summary>
    PrintWindow,

    /// <summary>BitBlt. Last-resort fallback.</summary>
    BitBlt
}
