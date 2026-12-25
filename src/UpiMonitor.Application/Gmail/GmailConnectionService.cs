using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Gmail;

public sealed class GmailConnectionService : IGmailConnectionService
{
    private readonly IGmailAccountRepository _gmailAccounts;
    private readonly IGoogleOAuthClient _googleOAuthClient;
    private readonly IGmailApiClient _gmailApiClient;
    private readonly IEnvelopeEncryptor _encryptor;
    private readonly ISyncJobService _syncJobs;
    private readonly IClock _clock;

    public GmailConnectionService(
        IGmailAccountRepository gmailAccounts,
        IGoogleOAuthClient googleOAuthClient,
        IGmailApiClient gmailApiClient,
        IEnvelopeEncryptor encryptor,
        ISyncJobService syncJobs,
        IClock clock)
    {
        _gmailAccounts = gmailAccounts;
        _googleOAuthClient = googleOAuthClient;
        _gmailApiClient = gmailApiClient;
        _encryptor = encryptor;
        _syncJobs = syncJobs;
        _clock = clock;
    }

    public async Task DisconnectAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = await _gmailAccounts.FindLatestByUserIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (account is null || account.ConnectionStatus == GmailConnectionStatus.Disconnected)
        {
            return;
        }

        if (account.EncryptedRefreshToken is not null && !string.IsNullOrWhiteSpace(account.TokenKeyVersion))
        {
            try
            {
                var refreshToken = _encryptor.Decrypt(account.EncryptedRefreshToken, account.TokenKeyVersion);
                try
                {
                    var accessToken = await _googleOAuthClient
                        .RefreshAccessTokenAsync(refreshToken, cancellationToken)
                        .ConfigureAwait(false);
                    await _gmailApiClient.StopWatchAsync(accessToken, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // Best-effort watch stop.
                }

                try
                {
                    await _googleOAuthClient.RevokeTokenAsync(refreshToken, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // Best-effort token revocation.
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Token may already be unreadable or revoked.
            }
        }

        account.EncryptedRefreshToken = null;
        account.TokenKeyVersion = null;
        account.WatchExpirationAt = null;
        account.ConnectionStatus = GmailConnectionStatus.Disconnected;
        account.UpdatedAt = _clock.UtcNow;
        await _gmailAccounts.SaveAccountAsync(account, "gmail.disconnected", cancellationToken).ConfigureAwait(false);
        await _syncJobs.CancelPendingForAccountAsync(account.Id, cancellationToken).ConfigureAwait(false);
    }
}
