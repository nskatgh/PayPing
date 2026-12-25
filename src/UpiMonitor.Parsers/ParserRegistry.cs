namespace UpiMonitor.Parsers;

public sealed class ParserRegistry : IParserRegistry
{
    public ParserRegistry(IEnumerable<ITransactionEmailParser> parsers)
    {
        Parsers = parsers.ToList();
    }

    public IReadOnlyList<ITransactionEmailParser> Parsers { get; }

    public ITransactionEmailParser? Select(EmailMessage message)
    {
        return Parsers.FirstOrDefault(parser => parser.CanParse(message));
    }
}
