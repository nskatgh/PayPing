using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Transactions;

public static class TransactionFingerprint
{
    public static string Create(
        Guid sourceMessageId,
        TransactionEventType eventType,
        decimal? amount,
        string? utrReference,
        DateTimeOffset? eventAt)
    {
        var raw = string.Join(
            '|',
            sourceMessageId.ToString("N"),
            eventType.ToString(),
            amount?.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty,
            utrReference ?? string.Empty,
            eventAt?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }
}
