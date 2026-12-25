using System.Text;
using System.Text.Json;

namespace UpiMonitor.Infrastructure.Gmail;

internal static class GmailMimeTextExtractor
{
    public static string Extract(JsonElement root)
    {
        if (!root.TryGetProperty("payload", out var payload))
        {
            return string.Empty;
        }

        var plain = FindPart(payload, "text/plain");
        if (!string.IsNullOrWhiteSpace(plain))
        {
            return plain;
        }

        return FindPart(payload, "text/html") ?? string.Empty;
    }

    private static string? FindPart(JsonElement part, string mimeType)
    {
        var currentMime = part.TryGetProperty("mimeType", out var mimeProperty)
            ? mimeProperty.GetString()
            : null;
        if (string.Equals(currentMime, mimeType, StringComparison.OrdinalIgnoreCase)
            && TryReadBody(part, out var body))
        {
            return body;
        }

        if (!part.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var child in parts.EnumerateArray())
        {
            var match = FindPart(child, mimeType);
            if (!string.IsNullOrWhiteSpace(match))
            {
                return match;
            }
        }

        return null;
    }

    private static bool TryReadBody(JsonElement part, out string body)
    {
        body = string.Empty;
        if (!part.TryGetProperty("body", out var bodyElement)
            || !bodyElement.TryGetProperty("data", out var dataElement))
        {
            return false;
        }

        var encoded = dataElement.GetString();
        if (string.IsNullOrWhiteSpace(encoded))
        {
            return false;
        }

        body = Encoding.UTF8.GetString(DecodeBase64Url(encoded));
        return true;
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '=');
        return Convert.FromBase64String(padded);
    }
}
