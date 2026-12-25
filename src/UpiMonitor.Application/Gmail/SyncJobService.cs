using UpiMonitor.Application.Abstractions;

namespace UpiMonitor.Application.Gmail;

public sealed class SyncJobService : ISyncJobService
{
    private readonly ISyncJobRepository _syncJobs;

    public SyncJobService(ISyncJobRepository syncJobs)
    {
        _syncJobs = syncJobs;
    }

    public Task EnqueueForAccountAsync(Guid gmailAccountId, CancellationToken cancellationToken)
    {
        return _syncJobs.EnqueueAsync(gmailAccountId, cancellationToken);
    }

    public Task CancelPendingForAccountAsync(Guid gmailAccountId, CancellationToken cancellationToken)
    {
        return _syncJobs.CancelPendingAsync(gmailAccountId, cancellationToken);
    }
}
