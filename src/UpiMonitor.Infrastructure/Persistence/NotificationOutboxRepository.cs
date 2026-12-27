using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class NotificationOutboxRepository : INotificationOutboxRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IClock _clock;

    public NotificationOutboxRepository(AppDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<NotificationOutboxItem?> TryClaimNextAsync(
        DateTimeOffset leaseExpiresAt,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidateId = await _dbContext.NotificationOutbox
                .AsNoTracking()
                .Where(entity =>
                    ((entity.Status == OutboxStatus.Pending || entity.Status == OutboxStatus.Retry)
                        && entity.NextAttemptAt <= now)
                    || (entity.Status == OutboxStatus.Processing && entity.NextAttemptAt <= now))
                .OrderBy(entity => entity.NextAttemptAt)
                .Select(entity => entity.Id)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            if (candidateId == Guid.Empty)
            {
                return null;
            }

            var claimed = await _dbContext.NotificationOutbox
                .Where(entity => entity.Id == candidateId
                    && (((entity.Status == OutboxStatus.Pending || entity.Status == OutboxStatus.Retry)
                            && entity.NextAttemptAt <= now)
                        || (entity.Status == OutboxStatus.Processing && entity.NextAttemptAt <= now)))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(entity => entity.Status, OutboxStatus.Processing)
                        .SetProperty(entity => entity.NextAttemptAt, leaseExpiresAt)
                        .SetProperty(entity => entity.AttemptCount, entity => entity.AttemptCount + 1),
                    cancellationToken)
                .ConfigureAwait(false);
            if (claimed == 0)
            {
                continue;
            }

            return await _dbContext.NotificationOutbox
                .AsNoTracking()
                .SingleAsync(entity => entity.Id == candidateId, cancellationToken)
                .ConfigureAwait(false);
        }

        return null;
    }

    public async Task MarkSentAsync(Guid id, string? errorCode, CancellationToken cancellationToken)
    {
        var item = await FindTrackedAsync(id, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return;
        }

        item.Status = OutboxStatus.Sent;
        item.LastErrorCode = errorCode;
        item.SentAt = _clock.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task MarkRetryAsync(
        Guid id,
        DateTimeOffset nextAttemptAt,
        string errorCode,
        CancellationToken cancellationToken)
    {
        var item = await FindTrackedAsync(id, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return;
        }

        item.Status = OutboxStatus.Retry;
        item.NextAttemptAt = nextAttemptAt;
        item.LastErrorCode = errorCode;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task MarkDeadLetterAsync(Guid id, string errorCode, CancellationToken cancellationToken)
    {
        var item = await FindTrackedAsync(id, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return;
        }

        item.Status = OutboxStatus.DeadLetter;
        item.LastErrorCode = errorCode;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task MarkCancelledAsync(Guid id, string reason, CancellationToken cancellationToken)
    {
        var item = await FindTrackedAsync(id, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return;
        }

        item.Status = OutboxStatus.Cancelled;
        item.LastErrorCode = reason;
        item.SentAt = _clock.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<Transaction?> FindTransactionAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        return _dbContext.Transactions
            .AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.Id == transactionId, cancellationToken);
    }

    public Task<TransactionEvent?> FindEventAsync(Guid transactionEventId, CancellationToken cancellationToken)
    {
        return _dbContext.TransactionEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.Id == transactionEventId, cancellationToken);
    }

    public Task<Device?> FindDeviceAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        return _dbContext.Devices
            .AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.Id == deviceId, cancellationToken);
    }

    public async Task MarkDeviceInvalidAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        var device = await _dbContext.Devices
            .FirstOrDefaultAsync(entity => entity.Id == deviceId, cancellationToken)
            .ConfigureAwait(false);
        if (device is null)
        {
            return;
        }

        device.Status = DeviceStatus.Invalid;
        device.UpdatedAt = _clock.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task<NotificationOutboxItem?> FindTrackedAsync(Guid id, CancellationToken cancellationToken)
    {
        return _dbContext.NotificationOutbox.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);
    }
}
