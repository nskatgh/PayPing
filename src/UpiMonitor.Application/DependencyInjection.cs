using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IGmailOAuthService, GmailOAuthService>();
        services.AddScoped<IGmailWatchService, GmailWatchService>();
        services.AddScoped<IGmailConnectionService, GmailConnectionService>();
        return services;
    }
}
