namespace UpiMonitor.Application.Abstractions;

public interface IPubSubPushTokenVerifier
{
    Task<bool> VerifyAsync(string bearerToken, CancellationToken cancellationToken);
}
