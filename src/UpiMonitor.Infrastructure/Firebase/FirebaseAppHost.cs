using FirebaseAdmin;
using FirebaseAdmin.Auth;

namespace UpiMonitor.Infrastructure.Firebase;

internal sealed class FirebaseAppHost
{
    private readonly object _gate = new();
    private FirebaseApp? _app;

    public FirebaseAuth GetAuth(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);

        lock (_gate)
        {
            _app ??= FirebaseApp.Create(new AppOptions
            {
                ProjectId = projectId
            });

            return FirebaseAuth.GetAuth(_app);
        }
    }
}
