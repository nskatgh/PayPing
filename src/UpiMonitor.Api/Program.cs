using Microsoft.AspNetCore.Authentication;
using UpiMonitor.Api.Authentication;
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
        builder.Services.AddAuthentication(FirebaseAuthenticationDefaults.Scheme)
            .AddScheme<AuthenticationSchemeOptions, FirebaseAuthenticationHandler>(
                FirebaseAuthenticationDefaults.Scheme,
                _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers();

        var app = builder.Build();
        app.UseUpiMonitorHostDefaults();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.Run();
    }
}
