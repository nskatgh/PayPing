using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.PubSub;

public sealed class GmailPushService : IGmailPushService
{
    private readonly IGmailAccountRepository _gmailAccounts;
    private readonly ISyncJobService _syncJobs;
    private readonly PubSubOptions _options;

    public GmailPushService(
        IGmailAccountRepository gmailAccounts,
        ISyncJobService syncJobs,
        IOptions<PubSubOptions> options)
    {
        _gmailAccounts = gmailAccounts;
        _syncJobs = syncJobs;
        _options = options.Value;
    }

    public async Task<GmailPushAcceptResult> AcceptAsync(string requestBody, CancellationToken cancellationToken)
    {
        if (!GmailPushPayloadParser.TryParse(requestBody, _options.Subscription, out var notification)
            || notification is null)
        {
            return GmailPushAcceptResult.Invalid;
        }

        var account = await _gmailAccounts
            .FindConnectedByGmailAddressAsync(notification.EmailAddress, cancellationToken)
            .ConfigureAwait(false);
        if (account is null || account.ConnectionStatus != GmailConnectionStatus.Connected)
        {
            return GmailPushAcceptResult.Ignored;
        }

        await _syncJobs.EnqueueForAccountAsync(account.Id, cancellationToken).ConfigureAwait(false);
        return GmailPushAcceptResult.Accepted;
    }
}
