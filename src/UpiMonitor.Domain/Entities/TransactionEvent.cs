using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class TransactionEvent
{
    public Guid Id { get; set; }

    public Guid TransactionId { get; set; }

    public Guid SourceMessageId { get; set; }

    public TransactionEventType EventType { get; set; }

    public TransactionStatus EventStatus { get; set; }

    public decimal? Amount { get; set; }

    public DateTimeOffset? EventAt { get; set; }

    public string ParserName { get; set; } = string.Empty;

    public string ParserVersion { get; set; } = string.Empty;

    public decimal? Confidence { get; set; }

    public string EventFingerprint { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public Transaction Transaction { get; set; } = null!;

    public IngestedMessage SourceMessage { get; set; } = null!;
}
