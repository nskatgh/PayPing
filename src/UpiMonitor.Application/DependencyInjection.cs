using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Application.PubSub;

namespace UpiMonitor.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IGmailOAuthService, GmailOAuthService>();
        services.AddScoped<IGmailWatchService, GmailWatchService>();
        services.AddScoped<IGmailConnectionService, GmailConnectionService>();
        services.AddScoped<ISyncJobService, SyncJobService>();
        services.AddScoped<IGmailPushService, GmailPushService>();
        services.AddScoped<IGmailHistorySyncService, GmailHistorySyncService>();
        return services;
    }
}
