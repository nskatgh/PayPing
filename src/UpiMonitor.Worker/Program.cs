using UpiMonitor.Application;
using UpiMonitor.Infrastructure;
using UpiMonitor.Infrastructure.Observability;
using UpiMonitor.Worker.Jobs;

namespace UpiMonitor.Worker;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddUpiMonitorHostDefaults("UpiMonitor.Worker");

        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddHostedService<GmailWatchRenewalWorker>();
        builder.Services.AddHostedService<GmailHistorySyncWorker>();
        builder.Services.AddHostedService<GmailReconciliationWorker>();
        builder.Services.AddHostedService<NotificationDispatchWorker>();
        builder.Services.AddHostedService<AccountDeletionWorker>();

        var app = builder.Build();
        app.UseUpiMonitorHostDefaults();
        app.Run();
    }
}
