using System.Security.Cryptography;
using System.Text;

namespace UpiMonitor.Application.Gmail;

public static class GmailMessageFingerprint
{
    public static string? Hash(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value.Trim())));
    }

    public static string? SenderDomain(string? from)
    {
        if (string.IsNullOrWhiteSpace(from))
        {
            return null;
        }

        var start = from.LastIndexOf('@');
        if (start < 0 || start == from.Length - 1)
        {
            return null;
        }

        var domain = from[(start + 1)..].Trim().TrimEnd('>');
        return string.IsNullOrWhiteSpace(domain) ? null : domain.ToLowerInvariant();
    }
}
