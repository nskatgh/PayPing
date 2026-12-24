using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Application.Auth;

namespace UpiMonitor.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        return services;
    }
}
