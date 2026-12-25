using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface ISyncJobRepository
{
    Task EnqueueAsync(Guid gmailAccountId, CancellationToken cancellationToken);

    Task CancelPendingAsync(Guid gmailAccountId, CancellationToken cancellationToken);

    Task<SyncJob?> FindByGmailAccountIdAsync(Guid gmailAccountId, CancellationToken cancellationToken);
}
