namespace UpiMonitor.Application.Auth;

public enum AccountDeletionRequestResult
{
    Accepted = 0,
    NotFound = 1,
    Unavailable = 2
}

public interface IAccountDeletionService
{
    Task<AccountDeletionRequestResult> RequestAsync(
        string firebaseUid,
        string? email,
        CancellationToken cancellationToken);

    Task<int> ProcessPendingAsync(CancellationToken cancellationToken);
}
