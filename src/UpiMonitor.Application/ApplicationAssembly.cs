namespace UpiMonitor.Application;

public static class ApplicationAssembly
{
    public static string Name => typeof(ApplicationAssembly).Assembly.GetName().Name ?? "UpiMonitor.Application";
}
