using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class GmailAccountRepository : IGmailAccountRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IClock _clock;

    public GmailAccountRepository(AppDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public Task<GmailAccount?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken)
    {
        return _dbContext.GmailAccounts.SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);
    }

    public Task<GmailAccount?> FindLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _dbContext.GmailAccounts
            .Where(account => account.UserId == userId)
            .OrderByDescending(account => account.ConnectionStatus == GmailConnectionStatus.Connected)
            .ThenByDescending(account => account.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<GmailAccount?> FindConnectedByGmailAddressAsync(string gmailAddress, CancellationToken cancellationToken)
    {
        var normalized = gmailAddress.Trim().ToLowerInvariant();
        return _dbContext.GmailAccounts
            .Where(account => account.ConnectionStatus == GmailConnectionStatus.Connected
                && account.User.Status == UserStatus.Active
                && account.GmailAddress.ToLower() == normalized)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GmailAccount>> FindConnectedDueForWatchRenewalAsync(
        DateTimeOffset renewIfExpiringBefore,
        CancellationToken cancellationToken)
    {
        return await _dbContext.GmailAccounts
            .Where(account => account.ConnectionStatus == GmailConnectionStatus.Connected
                && account.User.Status == UserStatus.Active
                && (account.WatchExpirationAt == null || account.WatchExpirationAt <= renewIfExpiringBefore))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GmailAccount>> FindConnectedDueForReconciliationAsync(
        DateTimeOffset staleIfSyncedBefore,
        CancellationToken cancellationToken)
    {
        return await _dbContext.GmailAccounts
            .Where(account => account.ConnectionStatus == GmailConnectionStatus.Connected
                && account.User.Status == UserStatus.Active
                && (account.LastSuccessfulSyncAt == null || account.LastSuccessfulSyncAt <= staleIfSyncedBefore))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SaveConnectedAccountAsync(GmailAccount account, bool isNew, CancellationToken cancellationToken)
    {
        if (isNew)
        {
            _dbContext.GmailAccounts.Add(account);
        }
        else
        {
            _dbContext.GmailAccounts.Update(account);
        }

        _dbContext.AuditEvents.Add(new AuditEvent
        {
            Id = Guid.NewGuid(),
            UserId = account.UserId,
            Action = "gmail.connected",
            CreatedAt = _clock.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAccountAsync(GmailAccount account, string auditAction, CancellationToken cancellationToken)
    {
        _dbContext.GmailAccounts.Update(account);
        _dbContext.AuditEvents.Add(new AuditEvent
        {
            Id = Guid.NewGuid(),
            UserId = account.UserId,
            Action = auditAction,
            CreatedAt = _clock.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AddConsentAsync(ConsentRecord consent, CancellationToken cancellationToken)
    {
        _dbContext.ConsentRecords.Add(consent);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
