using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface IGmailAccountRepository
{
    Task<GmailAccount?> FindLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveConnectedAccountAsync(GmailAccount account, bool isNew, CancellationToken cancellationToken);

    Task AddConsentAsync(ConsentRecord consent, CancellationToken cancellationToken);
}
