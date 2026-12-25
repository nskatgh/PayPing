using FirebaseAdmin;
using FirebaseAdmin.Auth;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;

namespace UpiMonitor.Infrastructure.Firebase;

internal sealed class FirebaseAppHost
{
    private readonly object _gate = new();
    private readonly ILogger<FirebaseAppHost> _logger;
    private FirebaseApp? _app;

    public FirebaseAppHost(ILogger<FirebaseAppHost> logger)
    {
        _logger = logger;
    }

    public FirebaseAuth GetAuth(string projectId)
    {
        return FirebaseAuth.GetAuth(EnsureApp(projectId));
    }

    public FirebaseMessaging GetMessaging(string projectId)
    {
        return FirebaseMessaging.GetMessaging(EnsureApp(projectId));
    }

    private FirebaseApp EnsureApp(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);

        lock (_gate)
        {
            _app ??= FirebaseApp.Create(new AppOptions
            {
                ProjectId = projectId,
                Credential = CreateCredential()
            });
            return _app;
        }
    }

    private GoogleCredential CreateCredential()
    {
        try
        {
            return GoogleCredential.GetApplicationDefault();
        }
        catch (Exception exception) when (
            exception is AggregateException or InvalidOperationException)
        {
            // Firebase Admin 3.7 requires a Credential object even for ID token
            // verification, which only needs the project ID and Google public keys.
            // FCM still needs a real service account or ADC.
            _logger.LogWarning(
                exception,
                "Google Application Default Credentials were not found. Firebase ID token verification will continue without a service account. FCM send requires ADC or a credential file.");
            return GoogleCredential.FromAccessToken("payping-id-token-verification");
        }
    }
}
