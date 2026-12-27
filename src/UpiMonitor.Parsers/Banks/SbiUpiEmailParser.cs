using System.Text.RegularExpressions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers.Banks;

public sealed partial class SbiUpiEmailParser : ITransactionEmailParser
{
    public string ParserName => "sbi-upi-email";

    public string Version => "1.2.0";

    public string BankName => "State Bank of India";

    public IReadOnlyList<string> SenderDomains { get; } =
    [
        "sbi.co.in",
        "alerts.sbi.co.in",
        "sbi.bank.in",
        "alerts.sbi.bank.in"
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

        var transferDebit = TransferDebitRegex().Match(text);
        if (transferDebit.Success)
        {
            return Build(TransactionEventType.Debit, transferDebit, text);
        }

        var debitedInr = DebitedInrRegex().Match(text);
        if (debitedInr.Success)
        {
            return Build(TransactionEventType.Debit, debitedInr, text);
        }

        var credit = CreditRegex().Match(text);
        if (credit.Success)
        {
            return Build(TransactionEventType.Credit, credit, text);
        }

        var transferCredit = TransferCreditRegex().Match(text);
        if (transferCredit.Success)
        {
            return Build(TransactionEventType.Credit, transferCredit, text);
        }

        var creditedInr = CreditedInrRegex().Match(text);
        if (creditedInr.Success)
        {
            return Build(TransactionEventType.Credit, creditedInr, text);
        }

        if (LooksLikeTransaction(text))
        {
            return ParseSupport.Review(ParserName, Version, "SBI UPI template was not recognized.");
        }

        return ParseSupport.Ignored(ParserName, Version);
    }

    private ParseResult Build(TransactionEventType eventType, Match match, string text)
    {
        ParseSupport.TryParseAmount(match.Groups["amount"].Value, out var amount);
        decimal? parsedAmount = amount > 0 ? amount : null;
        var date = match.Groups["date"].Success
            ? ParseSupport.ParseIndiaDate(match.Groups["date"].Value)
            : null;
        var utr = match.Groups["utr"].Success ? match.Groups["utr"].Value : null;
        var name = match.Groups["name"].Success ? match.Groups["name"].Value : null;
        var account = match.Groups["account"].Success ? match.Groups["account"].Value : null;
        if (parsedAmount is null)
        {
            return ParseSupport.Review(ParserName, Version, "SBI amount was missing.");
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

    private static bool LooksLikeTransaction(string text)
    {
        return text.Contains("upi", StringComparison.OrdinalIgnoreCase)
            || text.Contains("debit", StringComparison.OrdinalIgnoreCase)
            || text.Contains("credit", StringComparison.OrdinalIgnoreCase)
            || text.Contains("debited", StringComparison.OrdinalIgnoreCase)
            || text.Contains("credited", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(
        @"A/C\s+(?<account>X+\d+)\s+debited by\s+(?<amount>[\d,]+\.\d{1,2})\s+on date\s+(?<date>\d{2}[A-Za-z]{3}\d{2})\s+trf to\s+(?<name>[A-Za-z0-9][A-Za-z0-9 .]{1,60}?)(?:\s+Refno\s+(?<utr>\d{6,}))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DebitRegex();

    [GeneratedRegex(
        @"A/C\s+(?<account>X+\d+)\s+credited by\s+(?<amount>[\d,]+\.\d{1,2})\s+on date\s+(?<date>\d{2}[A-Za-z]{3}\d{2})\s+(?:trf|transfer) from\s+(?<name>[A-Za-z0-9][A-Za-z0-9 .]{1,60}?)(?:\s+Refno\s+(?<utr>\d{6,}))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreditRegex();

    [GeneratedRegex(
        @"A/C\s+(?<account>X+\d+)\s+has a debit(?:\s+by\s+[A-Za-z]+)?\s+of\s+(?:Rs\.?|INR|₹)\s*(?<amount>[\d,]+\.\d{1,2})\s+on\s+(?<date>\d{2}/\d{2}/\d{2,4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TransferDebitRegex();

    [GeneratedRegex(
        @"A/C\s+(?<account>X+\d+)\s+has a credit(?:\s+by\s+[A-Za-z]+)?\s+of\s+(?:Rs\.?|INR|₹)\s*(?<amount>[\d,]+\.\d{1,2})\s+on\s+(?<date>\d{2}/\d{2}/\d{2,4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TransferCreditRegex();

    [GeneratedRegex(
        @"A/C\s+(?<account>X+\d+)\s+Debited\s+(?:INR|Rs\.?|₹)\s*(?<amount>[\d,]+\.\d{1,2})\s+on\s+(?<date>\d{2}/\d{2}/\d{2,4})(?:\s*-?\s*Transferred to\s+(?<name>[A-Za-z][A-Za-z. ]{0,60}?))?(?:\.\s+Avl|\s+Avl|\.\s*$|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DebitedInrRegex();

    [GeneratedRegex(
        @"A/C\s+(?<account>X+\d+)\s+Credited\s+(?:INR|Rs\.?|₹)\s*(?<amount>[\d,]+\.\d{1,2})\s+on\s+(?<date>\d{2}/\d{2}/\d{2,4})(?:\s*-?\s*(?:Transferred|Received) from\s+(?<name>[A-Za-z][A-Za-z. ]{0,60}?))?(?:\.\s+Avl|\s+Avl|\.\s*$|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreditedInrRegex();

    [GeneratedRegex(
        @"(?<amount>[\d,]+\.\d{1,2}).{0,80}(?:failed|unsuccessful|declined)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FailedRegex();

    [GeneratedRegex(
        @"(?<amount>[\d,]+\.\d{1,2}).{0,80}(?:reversed|reversal)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReversalRegex();

    [GeneratedRegex(
        @"(?<amount>[\d,]+\.\d{1,2}).{0,80}refund",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RefundRegex();
}
