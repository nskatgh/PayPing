namespace UpiMonitor.Parsers;

public static class ParserAssembly
{
    public static string Name => typeof(ParserAssembly).Assembly.GetName().Name ?? "UpiMonitor.Parsers";
}
