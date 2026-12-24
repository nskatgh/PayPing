using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class Transaction
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public TransactionDirection Direction { get; set; }

    public decimal? Amount { get; set; }

    public string Currency { get; set; } = "INR";

    public TransactionStatus CurrentStatus { get; set; }

    public string? CounterpartyName { get; set; }

    public byte[]? CounterpartyUpiIdEncrypted { get; set; }

    public string? MaskedAccountIdentifier { get; set; }

    public string? BankName { get; set; }

    public string? UtrReference { get; set; }

    public DateTimeOffset? TransactionAt { get; set; }

    public DateTimeOffset FirstDetectedAt { get; set; }

    public DateTimeOffset LastUpdatedAt { get; set; }

    public decimal? Confidence { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;

    public ICollection<TransactionEvent> Events { get; set; } = new List<TransactionEvent>();
}
