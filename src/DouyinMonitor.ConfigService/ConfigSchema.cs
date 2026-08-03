using System.Text.Json.Serialization;

namespace DouyinMonitor.ConfigService;

/// <summary>
/// Full typed configuration model matching config.json schema.
/// </summary>
public class AppConfig
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = "2.0";

    [JsonPropertyName("application")]
    public ApplicationConfig Application { get; set; } = new();

    [JsonPropertyName("capture")]
    public CaptureConfig Capture { get; set; } = new();

    [JsonPropertyName("recognition")]
    public RecognitionConfig Recognition { get; set; } = new();

    [JsonPropertyName("alert")]
    public AlertConfig Alert { get; set; } = new();

    [JsonPropertyName("push")]
    public PushConfig Push { get; set; } = new();

    [JsonPropertyName("watchdog")]
    public WatchDogConfig WatchDog { get; set; } = new();

    [JsonPropertyName("logging")]
    public LoggingConfig Logging { get; set; } = new();

    [JsonPropertyName("windows")]
    public List<WindowConfig> Windows { get; set; } = new();

    [JsonPropertyName("wechatAutomation")]
    public WeChatAutomationConfig WeChatAutomation { get; set; } = new();
}

public class ApplicationConfig
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "抖音直播伴侣监控";

    [JsonPropertyName("startOnBoot")]
    public bool StartOnBoot { get; set; }

    [JsonPropertyName("startMinimized")]
    public bool StartMinimized { get; set; } = true;

    [JsonPropertyName("closeToTray")]
    public bool CloseToTray { get; set; } = true;

    [JsonPropertyName("language")]
    public string Language { get; set; } = "zh-CN";
}

public class CaptureConfig
{
    [JsonPropertyName("preferredBackend")]
    public string PreferredBackend { get; set; } = "auto";

    [JsonPropertyName("fallbackOrder")]
    public List<string> FallbackOrder { get; set; } = new() { "WGC", "DXGI", "PrintWindow", "BitBlt" };

    [JsonPropertyName("resolution")]
    public ResolutionConfig Resolution { get; set; } = new();

    [JsonPropertyName("colorFormat")]
    public string ColorFormat { get; set; } = "Bgra32";

    [JsonPropertyName("maxRetries")]
    public int MaxRetries { get; set; } = 3;

    [JsonPropertyName("retryIntervalMs")]
    public int RetryIntervalMs { get; set; } = 500;

    [JsonPropertyName("frequency")]
    public FrequencyConfig Frequency { get; set; } = new();
}

public class ResolutionConfig
{
    [JsonPropertyName("width")]
    public int Width { get; set; } = 1920;

    [JsonPropertyName("height")]
    public int Height { get; set; } = 1080;
}

public class FrequencyConfig
{
    [JsonPropertyName("normalMs")]
    public int NormalMs { get; set; } = 1000;

    [JsonPropertyName("suspiciousMs")]
    public int SuspiciousMs { get; set; } = 200;

    [JsonPropertyName("confirmedMs")]
    public int ConfirmedMs { get; set; } = 2000;
}

public class RecognitionConfig
{
    [JsonPropertyName("ocrEngine")]
    public string OcrEngine { get; set; } = "PaddleOCR_ONNX";

    [JsonPropertyName("ocrDevice")]
    public string OcrDevice { get; set; } = "auto";

    [JsonPropertyName("ocrKeywords")]
    public List<string> OcrKeywords { get; set; } = new()
    {
        "直播已断开", "请重新开播", "内容审核", "版本更新",
        "网络异常", "账号异常", "已停止直播", "请重新登录"
    };

    [JsonPropertyName("templateMatchThreshold")]
    public double TemplateMatchThreshold { get; set; } = 0.85;

    [JsonPropertyName("templateDirectory")]
    public string TemplateDirectory { get; set; } = string.Empty;

    [JsonPropertyName("multiFrameConfirmCount")]
    public int MultiFrameConfirmCount { get; set; } = 3;

    [JsonPropertyName("roiRegions")]
    public List<RoiRegionConfig> RoiRegions { get; set; } = new();
}

public class RoiRegionConfig
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("x")]
    public int X { get; set; }

    [JsonPropertyName("y")]
    public int Y { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }

    [JsonPropertyName("ruleType")]
    public string RuleType { get; set; } = "ocr";
}

public class AlertConfig
{
    [JsonPropertyName("coolDownSeconds")]
    public int CoolDownSeconds { get; set; } = 300;

    [JsonPropertyName("maxRetries")]
    public int MaxRetries { get; set; } = 3;

    [JsonPropertyName("retryIntervalsMs")]
    public List<int> RetryIntervalsMs { get; set; } = new() { 10_000, 30_000, 60_000 };

    [JsonPropertyName("screenshotHistoryCount")]
    public int ScreenshotHistoryCount { get; set; } = 5;

    [JsonPropertyName("queueCapacity")]
    public int QueueCapacity { get; set; } = 100;

    [JsonPropertyName("queueOverflowPolicy")]
    public string QueueOverflowPolicy { get; set; } = "DropOldest";
}

public class PushConfig
{
    [JsonPropertyName("channels")]
    public List<PushChannelConfig> Channels { get; set; } = new();
}

public class PushChannelConfig
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("webhookUrl")]
    public string? WebhookUrl { get; set; }

    [JsonPropertyName("sendKey")]
    public string? SendKey { get; set; }

    [JsonPropertyName("token")]
    public string? Token { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("method")]
    public string? Method { get; set; } = "POST";

    [JsonPropertyName("headers")]
    public Dictionary<string, string>? Headers { get; set; }

    // ---- Aliyun VMS specific (type = "aliyun_vms") ----

    /// <summary>Aliyun RAM AccessKey ID.</summary>
    [JsonPropertyName("accessKeyId")]
    public string? AccessKeyId { get; set; }

    /// <summary>Aliyun RAM AccessKey Secret. Treat as sensitive.</summary>
    [JsonPropertyName("accessKeySecret")]
    public string? AccessKeySecret { get; set; }

    /// <summary>Outbound number from your Aliyun number pool.</summary>
    [JsonPropertyName("calledShowNumber")]
    public string? CalledShowNumber { get; set; }

    /// <summary>Phone number to call (the one that should ring).</summary>
    [JsonPropertyName("calledNumber")]
    public string? CalledNumber { get; set; }

    /// <summary>Aliyun-issued TTS template code (e.g. "TTS_2xxxxxxx").</summary>
    [JsonPropertyName("ttsCode")]
    public string? TtsCode { get; set; }

    /// <summary>
    /// JSON object string passed to the TTS template. Supports placeholders
    /// ${alertType}, ${alertTitle}, ${alertDetail}, ${windowTitle}, ${time}.
    /// Default if omitted: {"alertType":"${alertType}"}.
    /// </summary>
    [JsonPropertyName("ttsParam")]
    public string? TtsParam { get; set; }

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("priority")]
    public int Priority { get; set; }
}

public class WatchDogConfig
{
    [JsonPropertyName("heartbeatTimeoutSeconds")]
    public int HeartbeatTimeoutSeconds { get; set; } = 15;

    [JsonPropertyName("cpuWarningThreshold")]
    public double CpuWarningThreshold { get; set; } = 80.0;

    [JsonPropertyName("cpuCircuitBreakerDurationSeconds")]
    public int CpuCircuitBreakerDurationSeconds { get; set; } = 60;

    [JsonPropertyName("memoryWarningThresholdMB")]
    public long MemoryWarningThresholdMB { get; set; } = 500;

    [JsonPropertyName("gdiWarningThreshold")]
    public int GdiWarningThreshold { get; set; } = 1000;

    [JsonPropertyName("healthCheckIntervalSeconds")]
    public int HealthCheckIntervalSeconds { get; set; } = 5;
}

public class LoggingConfig
{
    [JsonPropertyName("minimumLevel")]
    public string MinimumLevel { get; set; } = "Information";

    [JsonPropertyName("filePath")]
    public string FilePath { get; set; } = "./logs/";

    [JsonPropertyName("maxFileSizeMB")]
    public long MaxFileSizeMB { get; set; } = 100;

    [JsonPropertyName("maxRetentionDays")]
    public int MaxRetentionDays { get; set; } = 7;

    [JsonPropertyName("enableCrashDump")]
    public bool EnableCrashDump { get; set; } = true;
}

public class WeChatAutomationConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("contactName")]
    public string ContactName { get; set; } = string.Empty;

    [JsonPropertyName("callType")]
    public string CallType { get; set; } = "voice"; // "voice" or "video"

    [JsonPropertyName("activateDelayMs")]
    public int ActivateDelayMs { get; set; } = 800;

    [JsonPropertyName("keyPressDelayMs")]
    public int KeyPressDelayMs { get; set; } = 150;

    [JsonPropertyName("uiAutomationTimeoutMs")]
    public int UiAutomationTimeoutMs { get; set; } = 3000;

    [JsonPropertyName("callButtonOffsetX")]
    public int CallButtonOffsetX { get; set; } = 120;

    [JsonPropertyName("callButtonOffsetY")]
    public int CallButtonOffsetY { get; set; } = 30;

    [JsonPropertyName("weChatWindowClassName")]
    public string WeChatWindowClassName { get; set; } = "Qt51514QWindowIcon";
}

public class WindowConfig
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("processName")]
    public string ProcessName { get; set; } = "抖音直播伴侣";

    [JsonPropertyName("windowTitlePattern")]
    public string WindowTitlePattern { get; set; } = "抖音直播伴侣.*";

    [JsonPropertyName("rules")]
    public List<string> Rules { get; set; } = new();

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;
}
