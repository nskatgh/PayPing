using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface IGmailAccountRepository
{
    Task<GmailAccount?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken);

    Task<GmailAccount?> FindLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<GmailAccount?> FindConnectedByGmailAddressAsync(string gmailAddress, CancellationToken cancellationToken);

    Task<IReadOnlyList<GmailAccount>> FindConnectedDueForWatchRenewalAsync(
        DateTimeOffset renewIfExpiringBefore,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GmailAccount>> FindConnectedDueForReconciliationAsync(
        DateTimeOffset staleIfSyncedBefore,
        CancellationToken cancellationToken);

    Task SaveConnectedAccountAsync(GmailAccount account, bool isNew, CancellationToken cancellationToken);

    Task SaveAccountAsync(GmailAccount account, string auditAction, CancellationToken cancellationToken);

    Task AddConsentAsync(ConsentRecord consent, CancellationToken cancellationToken);
}
