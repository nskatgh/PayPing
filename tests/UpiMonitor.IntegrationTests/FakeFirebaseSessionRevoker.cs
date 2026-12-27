using UpiMonitor.Application.Abstractions;

namespace UpiMonitor.IntegrationTests;

public sealed class FakeFirebaseSessionRevoker : IFirebaseSessionRevoker
{
    public List<string> RevokedUids { get; } = [];

    public Task RevokeRefreshTokensAsync(string firebaseUid, CancellationToken cancellationToken)
    {
        RevokedUids.Add(firebaseUid);
        return Task.CompletedTask;
    }
}
