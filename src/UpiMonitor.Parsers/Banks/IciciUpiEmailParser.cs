namespace UpiMonitor.Parsers.Banks;

public sealed class IciciUpiEmailParser : ITransactionEmailParser
{
    public string ParserName => "icici-upi-email";

    public string Version => "2.0.0";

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

    public bool MatchesBankMarkers(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.MatchesAnyMarker(text, ["icici", "acct "]);
    }

    public ParseResult Parse(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.Parse(text, ParserName, Version, BankName);
    }
}
