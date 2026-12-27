using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface INotificationPreferenceRepository
{
    Task<NotificationPreference?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveAsync(NotificationPreference preference, bool isNew, CancellationToken cancellationToken);
}
