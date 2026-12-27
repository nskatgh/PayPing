namespace UpiMonitor.Application.Notifications;

public sealed record NotificationPreferences(
    bool NotifyCredits,
    bool NotifyDebits,
    bool NotifyStatusUpdates)
{
    public static NotificationPreferences Defaults { get; } = new(true, true, true);

    public bool Allows(string notificationType)
    {
        return notificationType switch
        {
            "upi_credit_detected" => NotifyCredits,
            "upi_debit_detected" => NotifyDebits,
            _ => NotifyStatusUpdates
        };
    }
}

public interface INotificationPreferenceService
{
    Task<NotificationPreferences> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task<NotificationPreferences> UpdateAsync(
        Guid userId,
        NotificationPreferences preferences,
        CancellationToken cancellationToken);
}
