namespace UpiMonitor.Parsers.Banks;

public sealed class SbiUpiEmailParser : ITransactionEmailParser
{
    public string ParserName => "sbi-upi-email";

    public string Version => "2.0.0";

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

    public bool MatchesBankMarkers(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.MatchesAnyMarker(text, ["sbi", "a/c ", "state bank"]);
    }

    public ParseResult Parse(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.Parse(text, ParserName, Version, BankName);
    }
}
