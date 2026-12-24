namespace UpiMonitor.Application.Auth;

public interface ICurrentUserService
{
    Task<CurrentUserResult> GetOrCreateAsync(string firebaseUid, string? email, CancellationToken cancellationToken);
}
