using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Gmail;

public interface IGmailWatchService
{
    Task<bool> TryStartWatchAsync(GmailAccount account, CancellationToken cancellationToken);

    Task<int> RenewDueWatchesAsync(CancellationToken cancellationToken);
}
