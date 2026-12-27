using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Auth;

public sealed class AccountDeletionService : IAccountDeletionService
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IUserRepository _users;
    private readonly IGmailConnectionService _gmailConnectionService;
    private readonly IAccountDeletionRepository _deletion;
    private readonly IFirebaseSessionRevoker _sessionRevoker;

    public AccountDeletionService(
        ICurrentUserService currentUserService,
        IUserRepository users,
        IGmailConnectionService gmailConnectionService,
        IAccountDeletionRepository deletion,
        IFirebaseSessionRevoker sessionRevoker)
    {
        _currentUserService = currentUserService;
        _users = users;
        _gmailConnectionService = gmailConnectionService;
        _deletion = deletion;
        _sessionRevoker = sessionRevoker;
    }

    public async Task<AccountDeletionRequestResult> RequestAsync(
        string firebaseUid,
        string? email,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firebaseUid);

        var existing = await _users.FindByFirebaseUidAsync(firebaseUid, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            var provisioned = await _currentUserService
                .GetOrCreateAsync(firebaseUid, email, cancellationToken)
                .ConfigureAwait(false);
            if (provisioned.Access != CurrentUserAccess.Allowed || provisioned.User is null)
            {
                return AccountDeletionRequestResult.Unavailable;
            }

            existing = await _users.FindByIdAsync(provisioned.User.Id, cancellationToken).ConfigureAwait(false);
            if (existing is null)
            {
                return AccountDeletionRequestResult.NotFound;
            }
        }

        if (existing.Status == UserStatus.Deleted)
        {
            return AccountDeletionRequestResult.Unavailable;
        }

        if (existing.Status == UserStatus.Active)
        {
            await _deletion.MarkDeletionPendingAsync(existing.Id, cancellationToken).ConfigureAwait(false);
        }

        await DisableAccountWorkAsync(existing, cancellationToken).ConfigureAwait(false);
        return AccountDeletionRequestResult.Accepted;
    }

    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        var pending = await _deletion.ListDeletionPendingAsync(cancellationToken).ConfigureAwait(false);
        var processed = 0;
        foreach (var user in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await DisableAccountWorkAsync(user, cancellationToken).ConfigureAwait(false);
            await _deletion.WipePersonalDataAsync(user.Id, cancellationToken).ConfigureAwait(false);
            processed++;
        }

        return processed;
    }

    private async Task DisableAccountWorkAsync(User user, CancellationToken cancellationToken)
    {
        await _gmailConnectionService.DisconnectAsync(user.Id, cancellationToken).ConfigureAwait(false);
        await _deletion.CancelQueuedNotificationsAsync(user.Id, cancellationToken).ConfigureAwait(false);
        await _deletion.DeactivateDevicesAsync(user.Id, cancellationToken).ConfigureAwait(false);

        try
        {
            await _sessionRevoker.RevokeRefreshTokensAsync(user.FirebaseUid, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Session revocation is best-effort. API access is already blocked by deletion_pending.
        }
    }
}
