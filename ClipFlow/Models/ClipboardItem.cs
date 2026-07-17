using System.Text.Json.Serialization;

namespace ClipFlow.Models;

public sealed class ClipboardItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ContentHash { get; set; }
    public required string PlainText { get; set; }
    public string SourceApplication { get; set; } = "未知应用";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset LastCopiedAt { get; set; } = DateTimeOffset.Now;
    public int CopyCount { get; set; } = 1;
    public bool IsPinned { get; set; }

    [JsonIgnore]
    public string ContentType => ContentClassifier.Classify(PlainText);

    [JsonIgnore]
    public string Preview
    {
        get
        {
            var normalized = PlainText.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
            return normalized.Length <= 160 ? normalized : normalized[..160] + "…";
        }
    }

    [JsonIgnore]
    public string RelativeTime => FormatRelativeTime(DateTimeOffset.Now - LastCopiedAt);

    private string FormatRelativeTime(TimeSpan elapsed)
    {
        if (elapsed.TotalSeconds < 60) return "刚刚";
        if (elapsed.TotalMinutes < 60) return $"{(int)elapsed.TotalMinutes} 分钟前";
        if (elapsed.TotalHours < 24) return $"{(int)elapsed.TotalHours} 小时前";
        if (elapsed.TotalDays < 7) return $"{(int)elapsed.TotalDays} 天前";
        return LastCopiedAt.ToString("yyyy-MM-dd");
    }
}

internal static class ContentClassifier
{
    public static string Classify(string text)
    {
        var value = text.Trim();
        if ((value.StartsWith('{') && value.EndsWith('}')) ||
            (value.StartsWith('[') && value.EndsWith(']')))
        {
            try
            {
                using var _ = System.Text.Json.JsonDocument.Parse(value);
                return "JSON";
            }
            catch (System.Text.Json.JsonException)
            {
                // Fall through to plain text.
            }
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            return "URL";

        if (value.Length is 10 or 13 && long.TryParse(value, out _))
            return "时间戳";

        if (value.Contains('\\') && (value.Contains(":\\") || value.StartsWith("\\\\")))
            return "路径";

        return "文本";
    }
}
