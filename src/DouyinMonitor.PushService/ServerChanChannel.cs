using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Server酱 (ServerChan) push channel — pushes alerts via WeChat Official Account.
/// API: POST https://sctapi.ftqq.com/{sendKey}.send (form-urlencoded)
/// Register at https://sct.ftqq.com/ to get a SendKey.
/// </summary>
public class ServerChanChannel : IPushChannel, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _sendKey;
    private bool _disposed;

    public string Name => "Server酱 (微信)";
    public int Priority { get; }
    public bool IsEnabled { get; }

    public ServerChanChannel(string sendKey, int priority = 2, bool enabled = true)
    {
        _sendKey = sendKey;
        Priority = priority;
        IsEnabled = enabled && !string.IsNullOrWhiteSpace(sendKey);
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<bool> SendAsync(AlertEvent alertEvent, CancellationToken ct)
    {
        if (!IsEnabled || _disposed) return false;

        try
        {
            var url = $"https://sctapi.ftqq.com/{_sendKey}.send";
            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["title"] = $"Monitor - {alertEvent.AlertType}",
                ["desp"] = $"## {alertEvent.AlertTitle}\n\n" +
                           $"- 详情: {alertEvent.AlertDetail}\n" +
                           $"- 置信度: {alertEvent.Confidence:P1}\n" +
                           $"- 时间: {alertEvent.Timestamp:yyyy-MM-dd HH:mm:ss}\n"
            });

            var response = await _httpClient.PostAsync(url, content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            // Server酱 returns {"code":0,...} on success, {"code":40001,...} on error
            var success = response.IsSuccessStatusCode && body.Contains("\"code\":0");
            if (!success)
            {
                // Write failure detail to a simple log file for debugging
                var logPath = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory, "push_debug.log");
                File.AppendAllText(logPath,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} FAIL: HTTP {(int)response.StatusCode} body={body[..Math.Min(body.Length, 300)]}\n");
            }
            return success;
        }
        catch (Exception ex)
        {
            var logPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "push_debug.log");
            File.AppendAllText(logPath,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} EXCEPTION: {ex.GetType().Name}: {ex.Message}\n");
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
