using System.Net.Http.Json;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Enterprise WeChat (企业微信) bot webhook push channel.
/// </summary>
public class WeComBotChannel : IPushChannel, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _webhookUrl;
    private bool _disposed;

    public string Name => "企业微信";
    public int Priority { get; }
    public bool IsEnabled { get; }

    public WeComBotChannel(string webhookUrl, int priority = 1, bool enabled = true)
    {
        _webhookUrl = webhookUrl;
        Priority = priority;
        IsEnabled = enabled && !string.IsNullOrWhiteSpace(webhookUrl);
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<bool> SendAsync(AlertEvent alertEvent, CancellationToken ct)
    {
        if (!IsEnabled || _disposed) return false;

        try
        {
            var message = BuildMessage(alertEvent);
            var response = await _httpClient.PostAsJsonAsync(_webhookUrl, message, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            // WeCom bot returns { "errcode": 0, "errmsg": "ok" } on success
            return response.IsSuccessStatusCode && body.Contains("\"errcode\":0");
        }
        catch
        {
            return false;
        }
    }

    private static PushMessage BuildMessage(AlertEvent alertEvent)
    {
        var content = $"""
            ⚠️ **弹窗监控告警**

            > 窗口: {alertEvent.WindowTitle}
            > 类型: {alertEvent.AlertTitle}
            > 详情: {alertEvent.AlertDetail}
            > 置信度: {alertEvent.Confidence:P1}
            > 时间: {alertEvent.Timestamp:yyyy-MM-dd HH:mm:ss}

            请及时检查直播伴侣状态！
            """;

        return PushMessage.CreateMarkdown(content);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _httpClient.Dispose();
    }
}
