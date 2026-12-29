namespace UpiMonitor.Parsers.Banks;

public sealed class HdfcUpiEmailParser : ITransactionEmailParser
{
    private readonly BankEmailParser _inner = IndianBankCatalog.CreateParser("hdfc-upi-email");

    public string ParserName => _inner.ParserName;

    public string Version => _inner.Version;

    public string BankName => _inner.BankName;

    public IReadOnlyList<string> SenderDomains => _inner.SenderDomains;

    public bool CanParse(EmailMessage message) => _inner.CanParse(message);

    public bool MatchesBankMarkers(EmailMessage message) => _inner.MatchesBankMarkers(message);

    public ParseResult Parse(EmailMessage message) => _inner.Parse(message);
}
