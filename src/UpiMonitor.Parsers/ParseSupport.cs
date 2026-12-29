using System.Globalization;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers;

internal static class ParseSupport
{
    public static readonly TimeSpan IndiaOffset = TimeSpan.FromHours(5.5);

    public static ParseResult Ignored(string parserName, string version)
    {
        return new ParseResult(
            MessageClassification.NonTransaction,
            [],
            [],
            ParseConfidence.High,
            parserName,
            version,
            RequiresReview: false,
            Unsupported: false);
    }

    public static ParseResult Review(string parserName, string version, string warning)
    {
        return new ParseResult(
            MessageClassification.Unknown,
            [],
            [warning],
            ParseConfidence.Low,
            parserName,
            version,
            RequiresReview: true,
            Unsupported: true);
    }

    public static ParseResult Success(
        string parserName,
        string version,
        ParsedTransactionEvent parsedEvent,
        ParseConfidence confidence,
        IReadOnlyList<string>? warnings = null)
    {
        return new ParseResult(
            MessageClassification.Transaction,
            [parsedEvent],
            warnings ?? [],
            confidence,
            parserName,
            version,
            RequiresReview: confidence == ParseConfidence.Low,
            Unsupported: false);
    }

    public static bool TryParseAmount(string? raw, out decimal amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var normalized = raw.Replace(",", string.Empty, StringComparison.Ordinal).Trim();
        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out amount)
            && amount > 0;
    }

    public static DateTimeOffset? ParseIndiaDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string[] formats =
        [
            "dd-MM-yy",
            "dd-MM-yyyy",
            "dd/MM/yy",
            "dd/MM/yyyy",
            "dd-MM-yy HH:mm",
            "dd-MM-yyyy HH:mm",
            "dd/MM/yy HH:mm",
            "dd/MM/yyyy HH:mm",
            "dd-MM-yy HH:mm:ss",
            "dd-MM-yyyy HH:mm:ss",
            "dd/MM/yy HH:mm:ss",
            "dd/MM/yyyy HH:mm:ss",
            "dd-MMM-yy",
            "dd-MMM-yyyy",
            "dd MMM yy",
            "dd MMM yyyy",
            "dd-MMM-yy HH:mm",
            "dd-MMM-yyyy HH:mm",
            "ddMMMyy",
            "ddMMMyyyy",
            "yyyy-MM-dd",
            "yyyy-MM-dd HH:mm:ss"
        ];

        if (DateTime.TryParseExact(
                raw.Trim(),
                formats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
        {
            return new DateTimeOffset(date, IndiaOffset).ToUniversalTime();
        }

        return null;
    }

    public static ParsedTransactionEvent CreateEvent(
        TransactionEventType eventType,
        decimal? amount,
        string? counterpartyName,
        string? counterpartyUpiId,
        string? maskedAccount,
        string bankName,
        string? utr,
        DateTimeOffset? transactionAt)
    {
        var direction = eventType switch
        {
            TransactionEventType.Credit or TransactionEventType.Refund => TransactionDirection.Credit,
            TransactionEventType.Debit or TransactionEventType.Reversal => TransactionDirection.Debit,
            _ => TransactionDirection.Unknown
        };
        var status = eventType switch
        {
            TransactionEventType.Failed => TransactionStatus.Failed,
            TransactionEventType.Refund => TransactionStatus.Refunded,
            TransactionEventType.Reversal => TransactionStatus.Reversed,
            TransactionEventType.Pending => TransactionStatus.Pending,
            TransactionEventType.Credit or TransactionEventType.Debit => TransactionStatus.Success,
            _ => TransactionStatus.Unknown
        };

        return new ParsedTransactionEvent(
            eventType,
            direction,
            status,
            amount,
            "INR",
            string.IsNullOrWhiteSpace(counterpartyName) ? null : counterpartyName.Trim(),
            string.IsNullOrWhiteSpace(counterpartyUpiId) ? null : counterpartyUpiId.Trim(),
            string.IsNullOrWhiteSpace(maskedAccount) ? null : maskedAccount.Trim(),
            bankName,
            string.IsNullOrWhiteSpace(utr) ? null : utr.Trim(),
            transactionAt,
            transactionAt is null ? null : "+05:30");
    }

    public static ParseConfidence ConfidenceFor(decimal? amount, DateTimeOffset? transactionAt, string? utr)
    {
        if (amount is null)
        {
            return ParseConfidence.Low;
        }

        if (transactionAt is null || string.IsNullOrWhiteSpace(utr))
        {
            return ParseConfidence.Medium;
        }

        return ParseConfidence.High;
    }
}
