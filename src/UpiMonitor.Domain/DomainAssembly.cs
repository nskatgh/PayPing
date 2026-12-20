namespace UpiMonitor.Domain;

public static class DomainAssembly
{
    public static string Name => typeof(DomainAssembly).Assembly.GetName().Name ?? "UpiMonitor.Domain";
}
