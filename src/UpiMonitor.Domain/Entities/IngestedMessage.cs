using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class IngestedMessage
{
    public Guid Id { get; set; }

    public Guid GmailAccountId { get; set; }

    public string GmailMessageId { get; set; } = string.Empty;

    public string? GmailThreadId { get; set; }

    public DateTimeOffset? InternalDate { get; set; }

    public string? SenderDomain { get; set; }

    public string? SubjectFingerprint { get; set; }

    public MessageClassification Classification { get; set; }

    public string? ParserName { get; set; }

    public string? ParserVersion { get; set; }

    public MessageProcessingStatus ProcessingStatus { get; set; }

    public string? FailureCode { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public GmailAccount GmailAccount { get; set; } = null!;

    public ICollection<TransactionEvent> TransactionEvents { get; set; } = new List<TransactionEvent>();
}
