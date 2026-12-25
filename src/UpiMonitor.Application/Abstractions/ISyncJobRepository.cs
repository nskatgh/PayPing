using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface ISyncJobRepository
{
    Task EnqueueAsync(Guid gmailAccountId, CancellationToken cancellationToken);

    Task CancelPendingAsync(Guid gmailAccountId, CancellationToken cancellationToken);

    Task<SyncJob?> FindByGmailAccountIdAsync(Guid gmailAccountId, CancellationToken cancellationToken);

    Task<SyncJob?> TryClaimNextAsync(
        string leaseOwner,
        DateTimeOffset leaseExpiresAt,
        CancellationToken cancellationToken);

    Task CompleteAsync(Guid jobId, DateTimeOffset claimedUpdatedAt, CancellationToken cancellationToken);

    Task ReleaseForRetryAsync(Guid jobId, DateTimeOffset retryAt, CancellationToken cancellationToken);
}
