namespace UpiMonitor.Domain.Entities;

public sealed class AuditEvent
{
    public Guid Id { get; set; }

    public Guid? UserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? MetadataJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public User? User { get; set; }
}
