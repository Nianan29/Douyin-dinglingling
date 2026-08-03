namespace DouyinMonitor.Shared.DTOs;

/// <summary>
/// Information about an identified target window.
/// </summary>
public class WindowInfo
{
    /// <summary>Unique window instance ID (process ID + creation index + title hash).</summary>
    public string WindowId { get; set; } = string.Empty;

    /// <summary>OS window handle (IntPtr as long for serialization).</summary>
    public long Handle { get; set; }

    public string ProcessName { get; set; } = string.Empty;
    public int ProcessId { get; set; }
    public string WindowTitle { get; set; } = string.Empty;

    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public bool IsMinimized { get; set; }
    public bool IsVisible { get; set; }
    public bool IsAlive { get; set; } = true;

    public DateTime DiscoveredAt { get; set; } = DateTime.UtcNow;
}
