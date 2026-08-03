using System.Text.Json.Serialization;

namespace DouyinMonitor.Shared.DTOs;

/// <summary>
/// Push message payload sent to notification channels.
/// </summary>
public class PushMessage
{
    [JsonPropertyName("msgtype")]
    public string MsgType { get; set; } = "text";

    [JsonPropertyName("text")]
    public PushTextContent? Text { get; set; }

    [JsonPropertyName("markdown")]
    public PushMarkdownContent? Markdown { get; set; }

    public static PushMessage CreateText(string content)
        => new()
        {
            MsgType = "text",
            Text = new PushTextContent { Content = content }
        };

    public static PushMessage CreateMarkdown(string content)
        => new()
        {
            MsgType = "markdown",
            Markdown = new PushMarkdownContent { Content = content }
        };
}

public class PushTextContent
{
    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

public class PushMarkdownContent
{
    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}
