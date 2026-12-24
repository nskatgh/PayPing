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
        return services;
    }
}
