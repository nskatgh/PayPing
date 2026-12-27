using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class AccountDeletionRepository : IAccountDeletionRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IClock _clock;

    public AccountDeletionRepository(AppDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<IReadOnlyList<User>> ListDeletionPendingAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.Users
            .Where(user => user.Status == UserStatus.DeletionPending)
            .OrderBy(user => user.UpdatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task MarkDeletionPendingAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users
            .SingleOrDefaultAsync(entity => entity.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        if (user is null || user.Status != UserStatus.Active)
        {
            return;
        }

        var now = _clock.UtcNow;
        user.Status = UserStatus.DeletionPending;
        user.UpdatedAt = now;
        _dbContext.AuditEvents.Add(new AuditEvent
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Action = "user.deletion_requested",
            CreatedAt = now
        });
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CancelQueuedNotificationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        await _dbContext.NotificationOutbox
            .Where(item => item.UserId == userId
                && (item.Status == OutboxStatus.Pending
                    || item.Status == OutboxStatus.Retry
                    || item.Status == OutboxStatus.Processing))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Status, OutboxStatus.Cancelled)
                    .SetProperty(item => item.LastErrorCode, "account_deletion")
                    .SetProperty(item => item.SentAt, now),
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task DeactivateDevicesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        await _dbContext.Devices
            .Where(device => device.UserId == userId && device.Status == DeviceStatus.Active)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(device => device.Status, DeviceStatus.Revoked)
                    .SetProperty(device => device.UpdatedAt, now),
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task WipePersonalDataAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        var user = await _dbContext.Users
            .SingleOrDefaultAsync(entity => entity.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        if (user is null || user.Status == UserStatus.Deleted)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        var accountIds = await _dbContext.GmailAccounts
            .Where(account => account.UserId == userId)
            .Select(account => account.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var transactionIds = await _dbContext.Transactions
            .Where(item => item.UserId == userId)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        await _dbContext.NotificationOutbox
            .Where(item => item.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        if (transactionIds.Count > 0)
        {
            await _dbContext.TransactionEvents
                .Where(item => transactionIds.Contains(item.TransactionId))
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        await _dbContext.Transactions
            .Where(item => item.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        if (accountIds.Count > 0)
        {
            await _dbContext.IngestedMessages
                .Where(item => accountIds.Contains(item.GmailAccountId))
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
            await _dbContext.SyncJobs
                .Where(item => accountIds.Contains(item.GmailAccountId))
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        await _dbContext.OAuthStates
            .Where(item => item.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await _dbContext.Devices
            .Where(item => item.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await _dbContext.ConsentRecords
            .Where(item => item.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await _dbContext.NotificationPreferences
            .Where(item => item.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await _dbContext.GmailAccounts
            .Where(item => item.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.UtcNow;
        user.Email = null;
        user.FirebaseUid = $"deleted:{user.Id:N}";
        user.Status = UserStatus.Deleted;
        user.UpdatedAt = now;
        _dbContext.AuditEvents.Add(new AuditEvent
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Action = "user.deletion_completed",
            CreatedAt = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }
}
