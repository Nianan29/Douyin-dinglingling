using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Aliyun Voice Messaging Service (VMS) — places a real phone call to the
/// configured number and reads out the alert via Aliyun's TTS engine.
///
/// Endpoint: https://dyvmsapi.aliyuncs.com/  (Action=SingleCallByTts)
///
/// User pre-requisites (one-time setup in Aliyun console):
///   1. Real-name verified Aliyun account.
///   2. Enable "Voice Messaging" (语音通信).
///   3. Apply for an outbound number pool — yields one CalledShowNumber.
///   4. Submit and get approval for a TTS template that contains the
///      placeholders you want to read out (e.g. "直播间 ${alertType}, 请立即检查").
///   5. Create a RAM sub-user with policy AliyunDyvmsFullAccess, copy
///      the AccessKeyId / AccessKeySecret. Never put a primary AK here.
///
/// Signing: standard Aliyun RPC v1.0 (HMAC-SHA1 + percent-encode + sort).
/// We avoid the official SDK to keep dependencies minimal — this is ~30 lines.
/// </summary>
public class AliyunVmsChannel : IPushChannel, IDisposable
{
    private const string Endpoint = "https://dyvmsapi.aliyuncs.com/";
    private const string ApiVersion = "2017-05-25";

    private readonly HttpClient _httpClient;
    private readonly string _accessKeyId;
    private readonly string _accessKeySecret;
    private readonly string _calledShowNumber;
    private readonly string _calledNumber;
    private readonly string _ttsCode;
    private readonly string _ttsParamTemplate;
    private readonly ILogManager? _log;
    private bool _disposed;

    public string Name => $"阿里云电话 → {Mask(_calledNumber)}";
    public int Priority { get; }
    public bool IsEnabled { get; }

    public AliyunVmsChannel(
        string accessKeyId,
        string accessKeySecret,
        string calledShowNumber,
        string calledNumber,
        string ttsCode,
        string? ttsParamTemplate,
        int priority,
        bool enabled,
        ILogManager? log = null)
    {
        _accessKeyId = accessKeyId ?? "";
        _accessKeySecret = accessKeySecret ?? "";
        _calledShowNumber = calledShowNumber ?? "";
        _calledNumber = calledNumber ?? "";
        _ttsCode = ttsCode ?? "";
        // Default param template: feeds alertType into a single ${alertType}
        // placeholder. Users can override via config to match their own TTS
        // template variables.
        _ttsParamTemplate = string.IsNullOrWhiteSpace(ttsParamTemplate)
            ? "{\"alertType\":\"${alertType}\"}"
            : ttsParamTemplate;
        Priority = priority;
        _log = log;

        IsEnabled = enabled
            && !string.IsNullOrWhiteSpace(_accessKeyId)
            && !string.IsNullOrWhiteSpace(_accessKeySecret)
            && !string.IsNullOrWhiteSpace(_calledShowNumber)
            && !string.IsNullOrWhiteSpace(_calledNumber)
            && !string.IsNullOrWhiteSpace(_ttsCode);

        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    public async Task<bool> SendAsync(AlertEvent alertEvent, CancellationToken ct)
    {
        if (!IsEnabled || _disposed) return false;

        try
        {
            var ttsParam = SubstitutePlaceholders(_ttsParamTemplate, alertEvent);

            var businessParams = new Dictionary<string, string>
            {
                ["Action"] = "SingleCallByTts",
                ["CalledShowNumber"] = _calledShowNumber,
                ["CalledNumber"] = _calledNumber,
                ["TtsCode"] = _ttsCode,
                ["TtsParam"] = ttsParam,
                ["OutId"] = alertEvent.AlertId,
            };

            var url = BuildSignedUrl(businessParams);
            var response = await _httpClient.GetAsync(url, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            // Aliyun returns {"Code":"OK","Message":"OK","CallId":"...","RequestId":"..."}
            // on success. Any other Code is a failure (e.g. "isv.MOBILE_NUMBER_ILLEGAL").
            var success = response.IsSuccessStatusCode && body.Contains("\"Code\":\"OK\"");
            if (!success)
            {
                _log?.Warn("AliyunVms",
                    $"Call failed (HTTP {(int)response.StatusCode}): " +
                    body[..Math.Min(body.Length, 300)],
                    traceId: alertEvent.TraceId);
            }
            else
            {
                _log?.Info("AliyunVms",
                    $"Call placed to {Mask(_calledNumber)} for {alertEvent.AlertType}",
                    traceId: alertEvent.TraceId);
            }
            return success;
        }
        catch (Exception ex)
        {
            _log?.Warn("AliyunVms", $"Exception calling Aliyun VMS: {ex.Message}",
                traceId: alertEvent.TraceId);
            return false;
        }
    }

    /// <summary>
    /// Replace placeholders in the user-provided TTS param JSON. Supported:
    /// ${alertType}, ${alertTitle}, ${alertDetail}, ${windowTitle}, ${time}.
    /// Values are JSON-string-escaped so they are safe to drop into a JSON
    /// literal context.
    /// </summary>
    private static string SubstitutePlaceholders(string template, AlertEvent alert)
    {
        return template
            .Replace("${alertType}", JsonEscape(alert.AlertType))
            .Replace("${alertTitle}", JsonEscape(alert.AlertTitle))
            .Replace("${alertDetail}", JsonEscape(alert.AlertDetail))
            .Replace("${windowTitle}", JsonEscape(alert.WindowTitle))
            .Replace("${time}", JsonEscape(alert.Timestamp.ToString("HH:mm:ss")));
    }

    private static string JsonEscape(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        // JsonSerializer.Serialize wraps in quotes; strip them so the value
        // can be inserted into the user's existing JSON literal.
        var json = JsonSerializer.Serialize(s);
        return json.Length >= 2 ? json[1..^1] : "";
    }

    /// <summary>
    /// Build a fully-signed Aliyun RPC request URL.
    /// Spec: https://help.aliyun.com/document_detail/315526.html
    /// </summary>
    private string BuildSignedUrl(Dictionary<string, string> businessParams)
    {
        // Common parameters required on every Aliyun RPC request
        var allParams = new Dictionary<string, string>(businessParams)
        {
            ["Format"] = "JSON",
            ["Version"] = ApiVersion,
            ["AccessKeyId"] = _accessKeyId,
            ["SignatureMethod"] = "HMAC-SHA1",
            ["Timestamp"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            ["SignatureVersion"] = "1.0",
            ["SignatureNonce"] = Guid.NewGuid().ToString("N"),
        };

        // 1. Sort params by key (ordinal)
        var sorted = allParams.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();

        // 2. Build canonicalized query string
        var canonical = new StringBuilder();
        foreach (var (k, v) in sorted)
        {
            if (canonical.Length > 0) canonical.Append('&');
            canonical.Append(PercentEncode(k));
            canonical.Append('=');
            canonical.Append(PercentEncode(v));
        }

        // 3. StringToSign = HTTPMethod + "&" + percentEncode("/") + "&" + percentEncode(canonical)
        var stringToSign = "GET&" + PercentEncode("/") + "&" + PercentEncode(canonical.ToString());

        // 4. HMAC-SHA1 with key = secret + "&"
        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(_accessKeySecret + "&"));
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(stringToSign)));

        // 5. Append signature and return final URL
        return $"{Endpoint}?Signature={PercentEncode(sig)}&{canonical}";
    }

    /// <summary>
    /// Aliyun-flavored percent encoding (RFC 3986).
    /// .NET's WebUtility.UrlEncode uses '+' for space and lowercase hex; we
    /// need uppercase hex and %20 for space, with !*'() also encoded.
    /// </summary>
    private static string PercentEncode(string value)
    {
        var encoded = WebUtility.UrlEncode(value) ?? "";
        return encoded
            .Replace("+", "%20")
            .Replace("*", "%2A")
            .Replace("%7e", "~", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Mask middle digits of a phone number for logging/UI display.</summary>
    private static string Mask(string phone)
    {
        if (string.IsNullOrEmpty(phone) || phone.Length < 7) return "****";
        return phone[..3] + "****" + phone[^4..];
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _httpClient.Dispose();
    }
}
