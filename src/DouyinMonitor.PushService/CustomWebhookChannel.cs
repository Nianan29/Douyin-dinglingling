using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Generic HTTP webhook push channel for custom integrations.
/// </summary>
public class CustomWebhookChannel : IPushChannel, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _url;
    private readonly string _method;
    private readonly Dictionary<string, string>? _headers;
    private bool _disposed;

    public string Name { get; }
    public int Priority { get; }
    public bool IsEnabled { get; }

    public CustomWebhookChannel(string name, string url, string method = "POST",
        Dictionary<string, string>? headers = null, int priority = 4, bool enabled = true)
    {
        Name = name;
        _url = url;
        _method = method.ToUpperInvariant();
        _headers = headers;
        Priority = priority;
        IsEnabled = enabled && !string.IsNullOrWhiteSpace(url);
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<bool> SendAsync(AlertEvent alertEvent, CancellationToken ct)
    {
        if (!IsEnabled || _disposed) return false;

        try
        {
            var json = JsonSerializer.Serialize(alertEvent);
            using var request = new HttpRequestMessage(new HttpMethod(_method), _url)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            if (_headers != null)
            {
                foreach (var (key, value) in _headers)
                    request.Headers.TryAddWithoutValidation(key, value);
            }

            var response = await _httpClient.SendAsync(request, ct);
            return response.IsSuccessStatusCode;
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
