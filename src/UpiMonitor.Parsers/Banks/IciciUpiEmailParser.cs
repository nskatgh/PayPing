using System.Text.RegularExpressions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers.Banks;

public sealed partial class IciciUpiEmailParser : ITransactionEmailParser
{
    public string ParserName => "icici-upi-email";

    public string Version => "1.0.0";

    public string BankName => "ICICI Bank";

    public IReadOnlyList<string> SenderDomains { get; } =
    [
        "icicibank.com",
        "icicibank.co.in"
    ];

    public bool CanParse(EmailMessage message)
    {
        return EmailAddress.DomainMatches(message.From, SenderDomains);
    }

    public ParseResult Parse(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        if (FailedRegex().IsMatch(text))
        {
            return Build(TransactionEventType.Failed, FailedRegex().Match(text), text);
        }

        if (ReversalRegex().IsMatch(text))
        {
            return Build(TransactionEventType.Reversal, ReversalRegex().Match(text), text);
        }

        if (RefundRegex().IsMatch(text))
        {
            return Build(TransactionEventType.Refund, RefundRegex().Match(text), text);
        }

        var debit = DebitRegex().Match(text);
        if (debit.Success)
        {
            return Build(TransactionEventType.Debit, debit, text);
        }

        var credit = CreditRegex().Match(text);
        if (credit.Success)
        {
            return Build(TransactionEventType.Credit, credit, text);
        }

        if (text.Contains("upi", StringComparison.OrdinalIgnoreCase))
        {
            return ParseSupport.Review(ParserName, Version, "ICICI UPI template was not recognized.");
        }

        return ParseSupport.Ignored(ParserName, Version);
    }

    private ParseResult Build(TransactionEventType eventType, Match match, string text)
    {
        ParseSupport.TryParseAmount(match.Groups["amount"].Value, out var amount);
        decimal? parsedAmount = amount > 0 ? amount : null;
        var date = ParseSupport.ParseIndiaDate(match.Groups["date"].Value);
        var utr = UtrRegex().Match(text) is { Success: true } utrMatch ? utrMatch.Groups["utr"].Value : null;
        var name = match.Groups["name"].Success ? match.Groups["name"].Value : null;
        var account = match.Groups["account"].Success ? match.Groups["account"].Value : null;
        if (parsedAmount is null)
        {
            return ParseSupport.Review(ParserName, Version, "ICICI amount was missing.");
        }

        var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(utr))
        {
            warnings.Add("UTR was not present.");
        }

        return ParseSupport.Success(
            ParserName,
            Version,
            ParseSupport.CreateEvent(eventType, parsedAmount, name, null, account, BankName, utr, date),
            ParseSupport.ConfidenceFor(parsedAmount, date, utr),
            warnings);
    }

    [GeneratedRegex(
        @"Acct\s+(?<account>X+\d+)\s+debited for Rs\.?\s*(?<amount>[\d,]+\.\d{2})\s+on\s+(?<date>\d{2}-[A-Za-z]{3}-\d{2,4});\s+(?<name>[A-Za-z0-9][A-Za-z0-9 .]{1,60}?)\s+credited",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DebitRegex();

    [GeneratedRegex(
        @"Acct\s+(?<account>X+\d+)\s+is credited with Rs\.?\s*(?<amount>[\d,]+\.\d{2})\s+on\s+(?<date>\d{2}-[A-Za-z]{3}-\d{2,4})\s+from\s+(?<name>[A-Za-z][A-Za-z .]{1,60}?)\.",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreditRegex();

    [GeneratedRegex(
        @"Rs\.?\s*(?<amount>[\d,]+\.\d{2}).{0,80}(?:failed|unsuccessful|declined)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FailedRegex();

    [GeneratedRegex(
        @"Rs\.?\s*(?<amount>[\d,]+\.\d{2}).{0,80}(?:reversed|reversal)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReversalRegex();

    [GeneratedRegex(
        @"Rs\.?\s*(?<amount>[\d,]+\.\d{2}).{0,80}refund",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RefundRegex();

    [GeneratedRegex(
        @"UPI:(?<utr>\d{6,})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UtrRegex();
}
