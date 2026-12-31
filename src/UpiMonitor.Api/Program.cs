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
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("Pwa", policy =>
            {
                policy.WithOrigins(BuildPwaOrigins(builder.Configuration))
                    .WithHeaders("Authorization", "Content-Type", "Accept")
                    .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS");
            });
        });

        var app = builder.Build();
        app.UseUpiMonitorHostDefaults();
        app.UseCors("Pwa");
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.Run();
    }

    internal static string[] BuildPwaOrigins(IConfiguration configuration)
    {
        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "http://localhost:5173",
            "http://127.0.0.1:5173"
        };

        var pwaBaseUrl = configuration["PublicUrls:PwaBaseUrl"];
        if (!string.IsNullOrWhiteSpace(pwaBaseUrl)
            && Uri.TryCreate(pwaBaseUrl, UriKind.Absolute, out var pwaUri)
            && (pwaUri.Scheme == Uri.UriSchemeHttps || pwaUri.Scheme == Uri.UriSchemeHttp))
        {
            origins.Add(pwaUri.GetLeftPart(UriPartial.Authority));
        }

        return origins.ToArray();
    }
}
