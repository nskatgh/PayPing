using UpiMonitor.Parsers.Banks;

namespace UpiMonitor.Parsers;

public static class ParserComposition
{
    public static IParserRegistry CreateDefaultRegistry()
    {
        return new ParserRegistry(
        [
            new HdfcUpiEmailParser(),
            new IciciUpiEmailParser(),
            new SbiUpiEmailParser()
        ]);
    }
}
