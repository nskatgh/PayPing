namespace UpiMonitor.Application.Gmail;

public interface IGmailOAuthService
{
    Task<GmailConnectSession> CreateConnectSessionAsync(
        Guid userId,
        CancellationToken cancellationToken,
        string? client = null);

    Task<GmailOAuthCallbackResult> CompleteCallbackAsync(
        string? code,
        string? state,
        string? error,
        CancellationToken cancellationToken);

    Task<GmailConnectionStatusResult> GetConnectionAsync(Guid userId, CancellationToken cancellationToken);
}
