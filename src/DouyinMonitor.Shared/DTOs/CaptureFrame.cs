namespace DouyinMonitor.Shared.DTOs;

/// <summary>
/// Captured frame with metadata for the recognition pipeline.
/// </summary>
public class CaptureFrame
{
    /// <summary>Raw pixel data in BGRA32 format.</summary>
    public byte[] PixelData { get; set; } = Array.Empty<byte>();

    public int Width { get; set; }
    public int Height { get; set; }
    public int Stride { get; set; }

    /// <summary>UTC timestamp when frame was captured.</summary>
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Which capture backend produced this frame.</summary>
    public string Backend { get; set; } = string.Empty;

    /// <summary>Target window ID.</summary>
    public string WindowId { get; set; } = string.Empty;

    /// <summary>Frame sequence number.</summary>
    public long FrameNumber { get; set; }

    /// <summary>ROI region this frame was cropped from.</summary>
    public int RoiX { get; set; }
    public int RoiY { get; set; }
    public int RoiWidth { get; set; }
    public int RoiHeight { get; set; }
}
