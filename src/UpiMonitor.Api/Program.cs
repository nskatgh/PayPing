using UpiMonitor.Application;
using UpiMonitor.Infrastructure;
using UpiMonitor.Infrastructure.Observability;

namespace UpiMonitor.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddUpiMonitorHostDefaults("UpiMonitor.Api");

        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddControllers();

        var app = builder.Build();
        app.UseUpiMonitorHostDefaults();
        app.MapControllers();
        app.Run();
    }
}
