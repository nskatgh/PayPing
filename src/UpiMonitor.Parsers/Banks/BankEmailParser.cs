namespace UpiMonitor.Parsers.Banks;

public sealed class BankEmailParser : ITransactionEmailParser
{
    public BankEmailParser(
        string parserName,
        string bankName,
        IReadOnlyList<string> senderDomains,
        IReadOnlyList<string> markers)
    {
        ParserName = parserName;
        BankName = bankName;
        SenderDomains = senderDomains;
        Markers = markers;
    }

    public string ParserName { get; }

    public string Version => "2.0.0";

    public string BankName { get; }

    public IReadOnlyList<string> SenderDomains { get; }

    private IReadOnlyList<string> Markers { get; }

    public bool CanParse(EmailMessage message)
    {
        return EmailAddress.DomainMatches(message.From, SenderDomains);
    }

    public bool MatchesBankMarkers(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.MatchesAnyMarker(text, Markers);
    }

    public ParseResult Parse(EmailMessage message)
    {
        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        return BankAlertFieldParser.Parse(text, ParserName, Version, BankName);
    }
}
