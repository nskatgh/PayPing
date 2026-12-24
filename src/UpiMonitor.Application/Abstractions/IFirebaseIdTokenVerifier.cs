using UpiMonitor.Application.Auth;

namespace UpiMonitor.Application.Abstractions;

public interface IFirebaseIdTokenVerifier
{
    Task<FirebaseIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken);
}
