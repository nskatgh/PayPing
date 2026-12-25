namespace UpiMonitor.Application.Gmail;

public interface IGmailHistorySyncService
{
    Task<int> ProcessDueJobsAsync(CancellationToken cancellationToken);

    Task<int> EnqueueReconciliationJobsAsync(CancellationToken cancellationToken);
}
