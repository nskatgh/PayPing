using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Infrastructure.Firebase;
using UpiMonitor.Infrastructure.Gmail;
using UpiMonitor.Infrastructure.GoogleOAuth;
using UpiMonitor.Infrastructure.Persistence;
using UpiMonitor.Infrastructure.PubSub;
using UpiMonitor.Infrastructure.Security;
using UpiMonitor.Infrastructure.Time;

namespace UpiMonitor.Infrastructure;

public static class DependencyInjection
{
    public const string PostgresConnectionName = "Postgres";

    // Allows the process to start when configuration is incomplete. Readiness fails until a real database is reachable.
    private const string UnconfiguredConnectionString =
        "Host=127.0.0.1;Port=1;Database=upimonitor;Username=upimonitor;Timeout=1;Pooling=false";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<FirebaseOptions>(configuration.GetSection(FirebaseOptions.SectionName));
        services.Configure<GoogleOAuthOptions>(configuration.GetSection(GoogleOAuthOptions.SectionName));
        services.Configure<GmailOptions>(configuration.GetSection(GmailOptions.SectionName));
        services.Configure<PublicUrlOptions>(configuration.GetSection(PublicUrlOptions.SectionName));
        services.Configure<TokenEncryptionOptions>(configuration.GetSection(TokenEncryptionOptions.SectionName));
        services.Configure<PubSubOptions>(configuration.GetSection(PubSubOptions.SectionName));
        services.Configure<NotificationOptions>(configuration.GetSection(NotificationOptions.SectionName));
        services.Configure<DeletionOptions>(configuration.GetSection(DeletionOptions.SectionName));

        var connectionString = configuration.GetConnectionString(PostgresConnectionName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = UnconfiguredConnectionString;
        }

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<FirebaseAppHost>();
        services.AddSingleton<IFirebaseIdTokenVerifier, FirebaseAdminIdTokenVerifier>();
        services.AddSingleton<MasterKeyLoader>();
        services.AddSingleton<IEnvelopeEncryptor, AesGcmEnvelopeEncryptor>();
        services.AddScoped<IOAuthStateRepository, OAuthStateRepository>();
        services.AddScoped<IGmailAccountRepository, GmailAccountRepository>();
        services.AddScoped<ISyncJobRepository, SyncJobRepository>();
        services.AddScoped<IIngestedMessageRepository, IngestedMessageRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<IDeviceRepository, DeviceRepository>();
        services.AddScoped<INotificationOutboxRepository, NotificationOutboxRepository>();
        services.AddScoped<INotificationPreferenceRepository, NotificationPreferenceRepository>();
        services.AddScoped<IAccountDeletionRepository, AccountDeletionRepository>();
        services.AddSingleton<IFcmSender, FirebaseFcmSender>();
        services.AddSingleton<IFirebaseSessionRevoker, FirebaseSessionRevoker>();
        services.AddSingleton<IPubSubPushTokenVerifier, GooglePubSubPushTokenVerifier>();
        services.AddHttpClient<IGoogleOAuthClient, GoogleOAuthHttpClient>();
        services.AddSingleton<GmailQuotaLimiter>();
        services.AddHttpClient<IGmailApiClient, GmailApiHttpClient>();

        return services;
    }
}
