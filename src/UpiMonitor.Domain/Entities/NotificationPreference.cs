namespace UpiMonitor.Domain.Entities;

public sealed class NotificationPreference
{
    public Guid UserId { get; set; }

    public bool NotifyCredits { get; set; } = true;

    public bool NotifyDebits { get; set; } = true;

    public bool NotifyStatusUpdates { get; set; } = true;

    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
