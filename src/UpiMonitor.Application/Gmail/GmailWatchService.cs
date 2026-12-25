using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Gmail;

public sealed class GmailWatchService : IGmailWatchService
{
    private readonly IGmailAccountRepository _gmailAccounts;
    private readonly IGoogleOAuthClient _googleOAuthClient;
    private readonly IGmailApiClient _gmailApiClient;
    private readonly IEnvelopeEncryptor _encryptor;
    private readonly IClock _clock;
    private readonly GmailOptions _gmailOptions;

    public GmailWatchService(
        IGmailAccountRepository gmailAccounts,
        IGoogleOAuthClient googleOAuthClient,
        IGmailApiClient gmailApiClient,
        IEnvelopeEncryptor encryptor,
        IClock clock,
        IOptions<GmailOptions> gmailOptions)
    {
        _gmailAccounts = gmailAccounts;
        _googleOAuthClient = googleOAuthClient;
        _gmailApiClient = gmailApiClient;
        _encryptor = encryptor;
        _clock = clock;
        _gmailOptions = gmailOptions.Value;
    }

    public async Task<bool> TryStartWatchAsync(GmailAccount account, CancellationToken cancellationToken)
    {
        if (account.ConnectionStatus != GmailConnectionStatus.Connected
            || account.EncryptedRefreshToken is null
            || string.IsNullOrWhiteSpace(account.TokenKeyVersion)
            || string.IsNullOrWhiteSpace(_gmailOptions.WatchTopic))
        {
            return false;
        }

        try
        {
            var accessToken = await GetAccessTokenAsync(account, cancellationToken).ConfigureAwait(false);
            var watch = await _gmailApiClient
                .WatchAsync(accessToken, _gmailOptions.WatchTopic, cancellationToken)
                .ConfigureAwait(false);

            account.LastHistoryId ??= watch.HistoryId;
            account.WatchExpirationAt = watch.Expiration;
            account.UpdatedAt = _clock.UtcNow;
            await _gmailAccounts.SaveAccountAsync(account, "gmail.watch_started", cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (GmailCredentialRevokedException)
        {
            account.ConnectionStatus = GmailConnectionStatus.ReconnectRequired;
            account.WatchExpirationAt = null;
            account.UpdatedAt = _clock.UtcNow;
            await _gmailAccounts.SaveAccountAsync(account, "gmail.reconnect_required", cancellationToken).ConfigureAwait(false);
            return false;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Keep the Gmail connection even if watch setup fails. Renewal will retry.
            return false;
        }
    }

    public async Task<int> RenewDueWatchesAsync(CancellationToken cancellationToken)
    {
        var leadHours = _gmailOptions.WatchRenewalLeadHours <= 0 ? 24 : _gmailOptions.WatchRenewalLeadHours;
        var dueBefore = _clock.UtcNow.AddHours(leadHours);
        var accounts = await _gmailAccounts
            .FindConnectedDueForWatchRenewalAsync(dueBefore, cancellationToken)
            .ConfigureAwait(false);

        var renewed = 0;
        foreach (var account in accounts)
        {
            if (await TryStartWatchAsync(account, cancellationToken).ConfigureAwait(false))
            {
                renewed++;
            }
        }

        return renewed;
    }

    private async Task<string> GetAccessTokenAsync(GmailAccount account, CancellationToken cancellationToken)
    {
        var refreshToken = _encryptor.Decrypt(account.EncryptedRefreshToken!, account.TokenKeyVersion!);
        return await _googleOAuthClient.RefreshAccessTokenAsync(refreshToken, cancellationToken).ConfigureAwait(false);
    }
}
