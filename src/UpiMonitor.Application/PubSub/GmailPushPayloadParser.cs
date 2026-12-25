using System.Text.Json;

namespace UpiMonitor.Application.PubSub;

public static class GmailPushPayloadParser
{
    public static bool TryParse(string requestBody, string? expectedSubscription, out GmailPushNotification? notification)
    {
        notification = null;
        if (string.IsNullOrWhiteSpace(requestBody))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(requestBody);
            var root = document.RootElement;
            if (!root.TryGetProperty("message", out var message)
                || !message.TryGetProperty("data", out var dataElement))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(expectedSubscription))
            {
                if (!root.TryGetProperty("subscription", out var subscriptionElement)
                    || !string.Equals(subscriptionElement.GetString(), expectedSubscription, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            var encoded = dataElement.GetString();
            if (string.IsNullOrWhiteSpace(encoded) || !TryDecodeBase64(encoded, out var jsonBytes))
            {
                return false;
            }

            using var payload = JsonDocument.Parse(jsonBytes);
            var email = ReadString(payload.RootElement, "emailAddress");
            var historyId = ReadString(payload.RootElement, "historyId");
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(historyId))
            {
                return false;
            }

            notification = new GmailPushNotification(email.Trim(), historyId.Trim());
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static bool TryDecodeBase64(string encoded, out byte[] bytes)
    {
        var normalized = encoded.Replace('-', '+').Replace('_', '/');
        switch (normalized.Length % 4)
        {
            case 2:
                normalized += "==";
                break;
            case 3:
                normalized += "=";
                break;
        }

        bytes = Convert.FromBase64String(normalized);
        return bytes.Length > 0;
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            _ => null
        };
    }
}
