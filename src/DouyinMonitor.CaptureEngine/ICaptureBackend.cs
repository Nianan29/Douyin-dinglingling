using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.CaptureEngine;

/// <summary>
/// Interface for screenshot capture backends.
/// </summary>
public interface ICaptureBackend
{
    /// <summary>Name of this backend.</summary>
    string Name { get; }

    /// <summary>Initialize the backend for a target window.</summary>
    bool Initialize(IntPtr hWnd);

    /// <summary>Capture a single frame. Returns null on failure.</summary>
    CaptureFrame? Capture(IntPtr hWnd);

    /// <summary>Check if this backend is available on the current system.</summary>
    bool IsAvailable { get; }

    /// <summary>Release resources.</summary>
    void Dispose();
}
