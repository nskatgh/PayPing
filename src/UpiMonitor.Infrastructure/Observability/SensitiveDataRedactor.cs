using System.Text.RegularExpressions;

namespace UpiMonitor.Infrastructure.Observability;

public static partial class SensitiveDataRedactor
{
    public const string RedactedValue = "[REDACTED]";

    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization",
        "Cookie",
        "Set-Cookie",
        "X-Api-Key",
        "access_token",
        "refresh_token",
        "id_token",
        "token",
        "password",
        "secret",
        "client_secret",
        "connectionstring",
        "upi",
        "upi_id",
        "counterparty_upi_id",
        "account_number",
        "accountnumber",
        "fcm_token",
        "fcmtoken"
    };

    public static bool IsSensitiveKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (SensitiveKeys.Contains(key))
        {
            return true;
        }

        return key.Contains("token", StringComparison.OrdinalIgnoreCase)
            || key.Contains("secret", StringComparison.OrdinalIgnoreCase)
            || key.Contains("password", StringComparison.OrdinalIgnoreCase)
            || key.Contains("authorization", StringComparison.OrdinalIgnoreCase);
    }

    public static string RedactHeaderValue(string headerName, string? value)
    {
        return IsSensitiveKey(headerName) ? RedactedValue : value ?? string.Empty;
    }

    public static string RedactText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var redacted = BearerTokenRegex().Replace(text, $"Bearer {RedactedValue}");
        redacted = JwtRegex().Replace(redacted, RedactedValue);
        redacted = UpiIdRegex().Replace(redacted, RedactedValue);
        return redacted;
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-._~\+\/]+=*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+", RegexOptions.CultureInvariant)]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"\b[A-Za-z0-9._-]{2,}@[A-Za-z]{2,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex UpiIdRegex();
}
