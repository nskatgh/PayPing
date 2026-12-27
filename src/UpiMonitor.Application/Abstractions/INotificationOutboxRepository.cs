using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface INotificationOutboxRepository
{
    Task<NotificationOutboxItem?> TryClaimNextAsync(
        DateTimeOffset leaseExpiresAt,
        CancellationToken cancellationToken);

    Task MarkSentAsync(Guid id, string? errorCode, CancellationToken cancellationToken);

    Task MarkRetryAsync(Guid id, DateTimeOffset nextAttemptAt, string errorCode, CancellationToken cancellationToken);

    Task MarkDeadLetterAsync(Guid id, string errorCode, CancellationToken cancellationToken);

    Task MarkCancelledAsync(Guid id, string reason, CancellationToken cancellationToken);

    Task<Transaction?> FindTransactionAsync(Guid transactionId, CancellationToken cancellationToken);

    Task<TransactionEvent?> FindEventAsync(Guid transactionEventId, CancellationToken cancellationToken);

    Task<Device?> FindDeviceAsync(Guid deviceId, CancellationToken cancellationToken);

    Task MarkDeviceInvalidAsync(Guid deviceId, CancellationToken cancellationToken);
}
