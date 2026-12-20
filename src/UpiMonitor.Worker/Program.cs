using UpiMonitor.Application;
using UpiMonitor.Infrastructure;
using UpiMonitor.Infrastructure.Observability;

namespace UpiMonitor.Worker;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddUpiMonitorHostDefaults("UpiMonitor.Worker");

        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(builder.Configuration);

        var app = builder.Build();
        app.UseUpiMonitorHostDefaults();
        app.Run();
    }
}
