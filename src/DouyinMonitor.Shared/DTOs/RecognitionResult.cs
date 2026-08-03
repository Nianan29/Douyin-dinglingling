namespace DouyinMonitor.Shared.DTOs;

/// <summary>
/// Result of a single recognition pass on a captured frame.
/// </summary>
public class RecognitionResult
{
    /// <summary>Whether any alert condition was detected.</summary>
    public bool Detected { get; set; }

    /// <summary>Type of the detected alert (e.g. "live_disconnected").</summary>
    public string AlertType { get; set; } = string.Empty;

    /// <summary>Human-readable alert title.</summary>
    public string AlertTitle { get; set; } = string.Empty;

    /// <summary>Detection confidence score (0.0 - 1.0).</summary>
    public double Confidence { get; set; }

    /// <summary>The matched template name, if template matching was used.</summary>
    public string? MatchedTemplate { get; set; }

    /// <summary>OCR-extracted text, if OCR was used.</summary>
    public string? OcrText { get; set; }

    /// <summary>Bounding box of the detected region in pixel coordinates.</summary>
    public int BoundingX { get; set; }
    public int BoundingY { get; set; }
    public int BoundingWidth { get; set; }
    public int BoundingHeight { get; set; }

    /// <summary>Which recognition layer produced the result.</summary>
    public string RecognitionLayer { get; set; } = string.Empty;

    /// <summary>Frame number that triggered this result.</summary>
    public long FrameNumber { get; set; }

    /// <summary>Processing time in milliseconds.</summary>
    public double ProcessingTimeMs { get; set; }

    public override string ToString()
        => Detected
            ? $"[HIT] {AlertTitle} ({AlertType}) conf={Confidence:F2} layer={RecognitionLayer}"
            : $"[MISS] layer={RecognitionLayer} time={ProcessingTimeMs:F1}ms";
}
