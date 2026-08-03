using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Bark push channel for iOS devices.
/// API: POST https://api.day.app/{deviceKey}/{title}/{body}
/// Free, open-source. Install the "Bark" app from the App Store to get a device key.
/// </summary>
public class BarkChannel : IPushChannel, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _deviceKey;
    private bool _disposed;

    public string Name => "Bark (iOS)";
    public int Priority { get; }
    public bool IsEnabled { get; }

    public BarkChannel(string deviceKey, int priority = 3, bool enabled = true)
    {
        _deviceKey = deviceKey;
        Priority = priority;
        IsEnabled = enabled && !string.IsNullOrWhiteSpace(deviceKey);
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<bool> SendAsync(AlertEvent alertEvent, CancellationToken ct)
    {
        if (!IsEnabled || _disposed) return false;

        try
        {
            var title = Uri.EscapeDataString(alertEvent.AlertTitle);
            var body = Uri.EscapeDataString(
                $"{alertEvent.AlertDetail}\n" +
                $"窗口: {alertEvent.WindowTitle}\n" +
                $"置信度: {alertEvent.Confidence:P1}\n" +
                $"时间: {alertEvent.Timestamp:yyyy-MM-dd HH:mm:ss}");
            var url = $"https://api.day.app/{_deviceKey}/{title}/{body}";

            var response = await _httpClient.PostAsync(url, null, ct);
            var respBody = await response.Content.ReadAsStringAsync(ct);

            // Bark returns {"code":200,"message":"success"} on success
            return response.IsSuccessStatusCode && respBody.Contains("\"code\":200");
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _httpClient.Dispose();
    }
}
