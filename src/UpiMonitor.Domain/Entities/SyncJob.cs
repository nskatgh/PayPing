using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class SyncJob
{
    public Guid Id { get; set; }

    public Guid GmailAccountId { get; set; }

    public SyncJobStatus Status { get; set; }

    public string? LeaseOwner { get; set; }

    public DateTimeOffset? LeaseExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public GmailAccount GmailAccount { get; set; } = null!;
}
