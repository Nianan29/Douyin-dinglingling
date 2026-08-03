namespace DouyinMonitor.Shared;

/// <summary>
/// Application-wide constants and default values.
/// </summary>
public static class Constants
{
    // App
    public const string AppName = "抖音直播伴侣监控";
    public const string AppVersion = "1.0.0-mvp";

    // Files
    public const string ConfigFileName = "config.json";
    public const string LogDirectory = "logs";
    public const string TemplateDirectory = "templates";
    public const string ScreenshotDirectory = "screenshots";
    public const string CrashDumpDirectory = "dumps";
    public const string DatabaseFileName = "monitor.db";
    public const string PendingAlertsFileName = "pending_alerts.json";

    // Target process
    public const string TargetProcessName = "直播伴侣";

    // Capture defaults
    public const int DefaultCaptureWidth = 1920;
    public const int DefaultCaptureHeight = 1080;
    public const int DefaultCaptureIntervalMs = 1000;
    public const int SuspiciousCaptureIntervalMs = 200;
    public const int ConfirmedCaptureIntervalMs = 2000;
    public const int MaxCaptureRetries = 3;
    public const int CaptureRetryIntervalMs = 500;

    // Recognition defaults
    public const double DefaultTemplateMatchThreshold = 0.85;
    public const int DefaultMultiFrameConfirmCount = 3;
    public const int RecognitionTimeoutMs = 500;

    // Alert defaults
    public const int DefaultAlertCooldownSeconds = 300;
    public const int MaxPushRetries = 3;
    public static readonly int[] RetryIntervalsMs = { 10_000, 30_000, 60_000 };
    public const int ScreenshotHistoryCount = 5;

    // Queue
    public const int AlertQueueCapacity = 100;

    // WatchDog defaults
    public const int HeartbeatTimeoutSeconds = 15;
    public const double CpuWarningThreshold = 80.0;
    public const int CpuCircuitBreakerDurationSeconds = 60;
    public const int CircuitBreakerCaptureIntervalMs = 5000;
    public const long MemoryWarningThresholdMB = 500;
    public const int GdiWarningThreshold = 1000;
    public const int HealthCheckIntervalSeconds = 5;

    // Logging
    public const long MaxLogFileSizeMB = 100;
    public const int MaxLogRetentionDays = 7;
}
