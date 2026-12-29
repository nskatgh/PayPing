namespace UpiMonitor.Parsers.Banks;

public sealed class HdfcUpiEmailParser : ITransactionEmailParser
{
    public string ParserName => "hdfc-upi-email";

    public string Version => "2.0.0";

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

    public bool MatchesBankMarkers(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.MatchesAnyMarker(text, ["hdfc", "vpa", "hdfcbank"]);
    }

    public ParseResult Parse(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.Parse(text, ParserName, Version, BankName);
    }
}
