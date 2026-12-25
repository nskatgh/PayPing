using System.Net;
using System.Text.RegularExpressions;

namespace UpiMonitor.Parsers;

public static partial class EmailTextNormalizer
{
    public static string Normalize(string? subject, string? body)
    {
        var combined = $"{subject}\n{body}";
        var withoutTags = TagRegex().Replace(combined, " ");
        var decoded = WebUtility.HtmlDecode(withoutTags);
        return WhitespaceRegex().Replace(decoded, " ").Trim();
    }

    [GeneratedRegex("<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}
