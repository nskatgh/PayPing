using System.Text.RegularExpressions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers.Banks;

public sealed partial class HdfcUpiEmailParser : ITransactionEmailParser
{
    public string ParserName => "hdfc-upi-email";

    public string Version => "1.0.0";

    public string BankName => "HDFC Bank";

    public IReadOnlyList<string> SenderDomains { get; } =
    [
        "hdfcbank.net",
        "hdfcbank.com",
        "hdfcbank.bank.in"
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

        if (text.Contains("upi", StringComparison.OrdinalIgnoreCase)
            || text.Contains("vpa", StringComparison.OrdinalIgnoreCase))
        {
            return ParseSupport.Review(ParserName, Version, "HDFC UPI template was not recognized.");
        }

        return ParseSupport.Ignored(ParserName, Version);
    }

    private ParseResult Build(TransactionEventType eventType, Match match, string text)
    {
        ParseSupport.TryParseAmount(match.Groups["amount"].Value, out var amount);
        decimal? parsedAmount = amount > 0 ? amount : null;
        var date = ParseSupport.ParseIndiaDate(match.Groups["date"].Value);
        var utr = UtrRegex().Match(text) is { Success: true } utrMatch ? utrMatch.Groups["utr"].Value : null;
        var upi = match.Groups["vpa"].Success ? match.Groups["vpa"].Value : null;
        var name = match.Groups["name"].Success ? match.Groups["name"].Value : null;
        var account = match.Groups["account"].Success ? match.Groups["account"].Value : null;
        var confidence = ParseSupport.ConfidenceFor(parsedAmount, date, utr);
        if (parsedAmount is null)
        {
            return ParseSupport.Review(ParserName, Version, "HDFC amount was missing.");
        }

        var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(utr))
        {
            warnings.Add("UTR was not present.");
        }

        return ParseSupport.Success(
            ParserName,
            Version,
            ParseSupport.CreateEvent(eventType, parsedAmount, name, upi, account, BankName, utr, date),
            confidence,
            warnings);
    }

    [GeneratedRegex(
        @"Rs\.?\s*(?<amount>[\d,]+\.\d{2})\s+has been debited from (?:account|a/c)\s+(?<account>[xX*\d]+)\s+to VPA\s+(?<vpa>[\w.\-]+@[\w.\-]+)(?:\s+(?<name>[A-Za-z][A-Za-z .]{1,60}?))?\s+on\s+(?<date>\d{2}-\d{2}-\d{2,4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DebitRegex();

    [GeneratedRegex(
        @"Rs\.?\s*(?<amount>[\d,]+\.\d{2})\s+is successfully credited to your account\s+(?<account>[xX*\d]+)\s+by VPA\s+(?<vpa>[\w.\-]+@[\w.\-]+)(?:\s+(?<name>[A-Za-z][A-Za-z .]{1,60}?))?\s+on\s+(?<date>\d{2}-\d{2}-\d{2,4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreditRegex();

    [GeneratedRegex(
        @"Rs\.?\s*(?<amount>[\d,]+\.\d{2}).{0,80}(?:failed|could not be processed|declined)",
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
        @"UPI transaction reference number is\s+(?<utr>\d{6,})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UtrRegex();
}
