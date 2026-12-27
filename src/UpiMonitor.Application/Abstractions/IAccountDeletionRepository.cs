using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface IAccountDeletionRepository
{
    Task<IReadOnlyList<User>> ListDeletionPendingAsync(CancellationToken cancellationToken);

    Task MarkDeletionPendingAsync(Guid userId, CancellationToken cancellationToken);

    Task CancelQueuedNotificationsAsync(Guid userId, CancellationToken cancellationToken);

    Task DeactivateDevicesAsync(Guid userId, CancellationToken cancellationToken);

    Task WipePersonalDataAsync(Guid userId, CancellationToken cancellationToken);
}
