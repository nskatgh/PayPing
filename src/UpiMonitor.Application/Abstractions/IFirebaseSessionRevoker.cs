namespace UpiMonitor.Application.Abstractions;

public interface IFirebaseSessionRevoker
{
    Task RevokeRefreshTokensAsync(string firebaseUid, CancellationToken cancellationToken);
}
