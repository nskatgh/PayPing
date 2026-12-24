using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class NotificationOutboxItem
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid? DeviceId { get; set; }

    public Guid? TransactionId { get; set; }

    public Guid? TransactionEventId { get; set; }

    public string NotificationType { get; set; } = string.Empty;

    public string DedupeKey { get; set; } = string.Empty;

    public string PayloadVersion { get; set; } = string.Empty;

    public OutboxStatus Status { get; set; }

    public int AttemptCount { get; set; }

    public DateTimeOffset NextAttemptAt { get; set; }

    public string? LastErrorCode { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public User User { get; set; } = null!;

    public Device? Device { get; set; }

    public Transaction? Transaction { get; set; }

    public TransactionEvent? TransactionEvent { get; set; }
}
