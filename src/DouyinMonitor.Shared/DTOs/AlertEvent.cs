namespace DouyinMonitor.Shared.DTOs;

/// <summary>
/// Alert event transferred from RecognitionEngine to AlertEngine and PushService.
/// </summary>
public class AlertEvent
{
    public string AlertId { get; set; } = Guid.NewGuid().ToString("N");
    public string WindowId { get; set; } = string.Empty;
    public string WindowTitle { get; set; } = string.Empty;
    public string AlertType { get; set; } = string.Empty;
    public string AlertTitle { get; set; } = string.Empty;
    public string AlertDetail { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string? ScreenshotBase64 { get; set; }
    public int RetryCount { get; set; }
    public string TraceId { get; set; } = Guid.NewGuid().ToString("N");
}
