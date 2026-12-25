namespace UpiMonitor.Parsers;

public interface IParserRegistry
{
    IReadOnlyList<ITransactionEmailParser> Parsers { get; }

    ITransactionEmailParser? Select(EmailMessage message);
}
