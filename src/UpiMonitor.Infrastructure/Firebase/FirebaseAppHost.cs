using FirebaseAdmin;
using FirebaseAdmin.Auth;
using FirebaseAdmin.Messaging;

namespace UpiMonitor.Infrastructure.Firebase;

internal sealed class FirebaseAppHost
{
    private readonly object _gate = new();
    private FirebaseApp? _app;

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
                ProjectId = projectId
            });
            return _app;
        }
    }
}
