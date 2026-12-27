using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Application.Notifications;
using UpiMonitor.Application.PubSub;
using UpiMonitor.Application.Transactions;
using UpiMonitor.Parsers;

namespace UpiMonitor.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IAccountDeletionService, AccountDeletionService>();
        services.AddScoped<INotificationPreferenceService, NotificationPreferenceService>();
        services.AddScoped<IGmailOAuthService, GmailOAuthService>();
        services.AddScoped<IGmailWatchService, GmailWatchService>();
        services.AddScoped<IGmailConnectionService, GmailConnectionService>();
        services.AddScoped<ISyncJobService, SyncJobService>();
        services.AddScoped<IGmailPushService, GmailPushService>();
        services.AddScoped<IGmailHistorySyncService, GmailHistorySyncService>();
        services.AddSingleton(_ => ParserComposition.CreateDefaultRegistry());
        services.AddSingleton<IMessageClassifier, MessageClassifier>();
        services.AddScoped<IMessageParseService, MessageParseService>();
        services.AddScoped<ITransactionPersistenceService, TransactionPersistenceService>();
        services.AddScoped<ITransactionQueryService, TransactionQueryService>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddScoped<INotificationDispatchService, NotificationDispatchService>();
        return services;
    }
}
