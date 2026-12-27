using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Notifications;

public sealed class NotificationPreferenceService : INotificationPreferenceService
{
    private readonly INotificationPreferenceRepository _preferences;
    private readonly IClock _clock;

    public NotificationPreferenceService(INotificationPreferenceRepository preferences, IClock clock)
    {
        _preferences = preferences;
        _clock = clock;
    }

    public async Task<NotificationPreferences> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var existing = await _preferences.FindByUserIdAsync(userId, cancellationToken).ConfigureAwait(false);
        return existing is null
            ? NotificationPreferences.Defaults
            : ToModel(existing);
    }

    public async Task<NotificationPreferences> UpdateAsync(
        Guid userId,
        NotificationPreferences preferences,
        CancellationToken cancellationToken)
    {
        var existing = await _preferences.FindByUserIdAsync(userId, cancellationToken).ConfigureAwait(false);
        var isNew = existing is null;
        existing ??= new NotificationPreference { UserId = userId };
        existing.NotifyCredits = preferences.NotifyCredits;
        existing.NotifyDebits = preferences.NotifyDebits;
        existing.NotifyStatusUpdates = preferences.NotifyStatusUpdates;
        existing.UpdatedAt = _clock.UtcNow;
        await _preferences.SaveAsync(existing, isNew, cancellationToken).ConfigureAwait(false);
        return ToModel(existing);
    }

    private static NotificationPreferences ToModel(NotificationPreference preference)
    {
        return new NotificationPreferences(
            preference.NotifyCredits,
            preference.NotifyDebits,
            preference.NotifyStatusUpdates);
    }
}
