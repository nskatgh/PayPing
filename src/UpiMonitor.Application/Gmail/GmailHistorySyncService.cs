using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Gmail;

public sealed class GmailHistorySyncService : IGmailHistorySyncService
{
    private readonly ISyncJobRepository _syncJobs;
    private readonly IGmailAccountRepository _gmailAccounts;
    private readonly IUserRepository _users;
    private readonly IIngestedMessageRepository _messages;
    private readonly IMessageParseService _messageParseService;
    private readonly IGoogleOAuthClient _googleOAuthClient;
    private readonly IGmailApiClient _gmailApiClient;
    private readonly IEnvelopeEncryptor _encryptor;
    private readonly IClock _clock;
    private readonly GmailOptions _gmailOptions;
    private readonly string _leaseOwner = $"{Environment.MachineName}:{Environment.ProcessId}";

    public GmailHistorySyncService(
        ISyncJobRepository syncJobs,
        IGmailAccountRepository gmailAccounts,
        IUserRepository users,
        IIngestedMessageRepository messages,
        IMessageParseService messageParseService,
        IGoogleOAuthClient googleOAuthClient,
        IGmailApiClient gmailApiClient,
        IEnvelopeEncryptor encryptor,
        IClock clock,
        IOptions<GmailOptions> gmailOptions)
    {
        _syncJobs = syncJobs;
        _gmailAccounts = gmailAccounts;
        _users = users;
        _messages = messages;
        _messageParseService = messageParseService;
        _googleOAuthClient = googleOAuthClient;
        _gmailApiClient = gmailApiClient;
        _encryptor = encryptor;
        _clock = clock;
        _gmailOptions = gmailOptions.Value;
    }

    public async Task<int> ProcessDueJobsAsync(CancellationToken cancellationToken)
    {
        var processed = 0;
        var leaseSeconds = _gmailOptions.SyncLeaseSeconds <= 0 ? 900 : _gmailOptions.SyncLeaseSeconds;

        while (!cancellationToken.IsCancellationRequested)
        {
            var claimed = await _syncJobs
                .TryClaimNextAsync(_leaseOwner, _clock.UtcNow.AddSeconds(leaseSeconds), cancellationToken)
                .ConfigureAwait(false);
            if (claimed is null)
            {
                break;
            }

            await ProcessClaimedJobAsync(claimed, cancellationToken).ConfigureAwait(false);
            processed++;
        }

        return processed;
    }

    public async Task<int> EnqueueReconciliationJobsAsync(CancellationToken cancellationToken)
    {
        var intervalMinutes = _gmailOptions.ReconciliationIntervalMinutes <= 0
            ? 30
            : _gmailOptions.ReconciliationIntervalMinutes;
        var staleBefore = _clock.UtcNow.AddMinutes(-intervalMinutes);
        var accounts = await _gmailAccounts
            .FindConnectedDueForReconciliationAsync(staleBefore, cancellationToken)
            .ConfigureAwait(false);

        var enqueued = 0;
        foreach (var account in accounts)
        {
            var job = await _syncJobs.FindByGmailAccountIdAsync(account.Id, cancellationToken).ConfigureAwait(false);
            if (job is not null
                && (job.Status == SyncJobStatus.Pending
                    || (job.Status == SyncJobStatus.Running
                        && job.LeaseExpiresAt is not null
                        && job.LeaseExpiresAt > _clock.UtcNow)))
            {
                continue;
            }

            await _syncJobs.EnqueueAsync(account.Id, cancellationToken).ConfigureAwait(false);
            enqueued++;
        }

        return enqueued;
    }

    private async Task ProcessClaimedJobAsync(SyncJob job, CancellationToken cancellationToken)
    {
        var claimedUpdatedAt = job.UpdatedAt;
        var account = await _gmailAccounts.FindByIdAsync(job.GmailAccountId, cancellationToken).ConfigureAwait(false);
        var user = account is null
            ? null
            : await _users.FindByIdAsync(account.UserId, cancellationToken).ConfigureAwait(false);
        if (account is null
            || user is null
            || user.Status != UserStatus.Active
            || account.ConnectionStatus != GmailConnectionStatus.Connected
            || account.EncryptedRefreshToken is null
            || string.IsNullOrWhiteSpace(account.TokenKeyVersion))
        {
            await _syncJobs.CompleteAsync(job.Id, claimedUpdatedAt, cancellationToken).ConfigureAwait(false);
            return;
        }

        try
        {
            var accessToken = await GetAccessTokenAsync(account, cancellationToken).ConfigureAwait(false);
            var checkpoint = await SyncAccountAsync(account, accessToken, cancellationToken).ConfigureAwait(false);

            account.LastHistoryId = checkpoint;
            account.LastSuccessfulSyncAt = _clock.UtcNow;
            account.LastSyncStatus = "succeeded";
            account.UpdatedAt = _clock.UtcNow;
            await _gmailAccounts.SaveAccountAsync(account, "gmail.history_synced", cancellationToken).ConfigureAwait(false);
            await _syncJobs.CompleteAsync(job.Id, claimedUpdatedAt, cancellationToken).ConfigureAwait(false);
        }
        catch (GmailCredentialRevokedException)
        {
            account.ConnectionStatus = GmailConnectionStatus.ReconnectRequired;
            account.WatchExpirationAt = null;
            account.LastSyncStatus = "reconnect_required";
            account.UpdatedAt = _clock.UtcNow;
            await _gmailAccounts.SaveAccountAsync(account, "gmail.reconnect_required", cancellationToken).ConfigureAwait(false);
            await _syncJobs.CompleteAsync(job.Id, claimedUpdatedAt, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            account.LastSyncStatus = "failed";
            account.UpdatedAt = _clock.UtcNow;
            await _gmailAccounts.SaveAccountAsync(account, "gmail.history_sync_failed", cancellationToken).ConfigureAwait(false);
            var retryDelaySeconds = _gmailOptions.SyncRetryDelaySeconds <= 0 ? 60 : _gmailOptions.SyncRetryDelaySeconds;
            if (exception is GmailQuotaExceededException)
            {
                retryDelaySeconds = Math.Max(retryDelaySeconds, 60);
            }

            var jitterSeconds = Random.Shared.Next(0, 11);
            await _syncJobs
                .ReleaseForRetryAsync(job.Id, _clock.UtcNow.AddSeconds(retryDelaySeconds + jitterSeconds), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task<string> SyncAccountAsync(
        GmailAccount account,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (account.LastSuccessfulSyncAt is null || string.IsNullOrWhiteSpace(account.LastHistoryId))
        {
            await RecoverLookbackAsync(accessToken, account.Id, cancellationToken).ConfigureAwait(false);
        }

        if (!string.IsNullOrWhiteSpace(account.LastHistoryId))
        {
            try
            {
                var historyId = await SyncHistoryAsync(accessToken, account.Id, account.LastHistoryId, cancellationToken)
                    .ConfigureAwait(false);
                await _messageParseService.ParsePendingAsync(account, accessToken, cancellationToken).ConfigureAwait(false);
                return historyId;
            }
            catch (GmailHistoryExpiredException)
            {
                await RecoverLookbackAsync(accessToken, account.Id, cancellationToken).ConfigureAwait(false);
            }
        }

        await _messageParseService.ParsePendingAsync(account, accessToken, cancellationToken).ConfigureAwait(false);

        var profile = await _gmailApiClient.GetProfileAsync(accessToken, cancellationToken).ConfigureAwait(false);
        return profile.HistoryId;
    }

    private async Task<string> SyncHistoryAsync(
        string accessToken,
        Guid accountId,
        string startHistoryId,
        CancellationToken cancellationToken)
    {
        string? pageToken = null;
        var latestHistoryId = startHistoryId;
        do
        {
            var page = await _gmailApiClient
                .ListHistoryAsync(accessToken, startHistoryId, pageToken, cancellationToken)
                .ConfigureAwait(false);
            latestHistoryId = page.HistoryId;
            foreach (var messageId in page.AddedMessageIds)
            {
                await IngestMessageAsync(accessToken, accountId, messageId, cancellationToken).ConfigureAwait(false);
            }

            pageToken = page.NextPageToken;
        }
        while (!string.IsNullOrWhiteSpace(pageToken));

        return latestHistoryId;
    }

    private async Task RecoverLookbackAsync(string accessToken, Guid accountId, CancellationToken cancellationToken)
    {
        var lookbackDays = _gmailOptions.LookbackDays <= 0 ? 30 : _gmailOptions.LookbackDays;
        var query = $"newer_than:{lookbackDays}d";
        string? pageToken = null;
        do
        {
            var page = await _gmailApiClient
                .ListMessagesAsync(accessToken, query, pageToken, cancellationToken)
                .ConfigureAwait(false);
            foreach (var messageId in page.MessageIds)
            {
                await IngestMessageAsync(accessToken, accountId, messageId, cancellationToken).ConfigureAwait(false);
            }

            pageToken = page.NextPageToken;
        }
        while (!string.IsNullOrWhiteSpace(pageToken));
    }

    private async Task IngestMessageAsync(
        string accessToken,
        Guid accountId,
        string messageId,
        CancellationToken cancellationToken)
    {
        if (await _messages.ExistsAsync(accountId, messageId, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var metadata = await _gmailApiClient
            .GetMessageMetadataAsync(accessToken, messageId, cancellationToken)
            .ConfigureAwait(false);
        if (metadata is null)
        {
            return;
        }

        await _messages.UpsertReceivedAsync(accountId, metadata, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> GetAccessTokenAsync(GmailAccount account, CancellationToken cancellationToken)
    {
        var refreshToken = _encryptor.Decrypt(account.EncryptedRefreshToken!, account.TokenKeyVersion!);
        return await _googleOAuthClient.RefreshAccessTokenAsync(refreshToken, cancellationToken).ConfigureAwait(false);
    }
}
