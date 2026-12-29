namespace UpiMonitor.Parsers;

public interface ITransactionEmailParser
{
    string ParserName { get; }

    string Version { get; }

    string BankName { get; }

    IReadOnlyList<string> SenderDomains { get; }

    bool CanParse(EmailMessage message);

    bool MatchesBankMarkers(EmailMessage message);

    ParseResult Parse(EmailMessage message);
}
