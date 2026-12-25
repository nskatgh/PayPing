using System.Globalization;
using System.Text;

namespace UpiMonitor.Application.Transactions;

public static class TransactionCursor
{
    public static string Encode(DateTimeOffset sortAt, Guid id)
    {
        var raw = string.Concat(
            sortAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            "|",
            id.ToString("N"));
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryDecode(string? cursor, out DateTimeOffset sortAt, out Guid id)
    {
        sortAt = default;
        id = default;
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return false;
        }

        try
        {
            var padded = cursor.Replace('-', '+').Replace('_', '/');
            padded = padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '=');
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            var separator = raw.LastIndexOf('|');
            if (separator <= 0 || separator == raw.Length - 1)
            {
                return false;
            }

            if (!DateTimeOffset.TryParse(
                    raw[..separator],
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out sortAt)
                || !Guid.TryParseExact(raw[(separator + 1)..], "N", out id))
            {
                return false;
            }

            sortAt = sortAt.ToUniversalTime();
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
