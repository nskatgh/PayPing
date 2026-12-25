namespace UpiMonitor.Application.Gmail;

public interface ISyncJobService
{
    Task EnqueueForAccountAsync(Guid gmailAccountId, CancellationToken cancellationToken);

    Task CancelPendingForAccountAsync(Guid gmailAccountId, CancellationToken cancellationToken);
}
