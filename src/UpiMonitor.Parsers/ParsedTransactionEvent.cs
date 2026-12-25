using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers;

public sealed record ParsedTransactionEvent(
    TransactionEventType EventType,
    TransactionDirection Direction,
    TransactionStatus Status,
    decimal? Amount,
    string Currency,
    string? CounterpartyName,
    string? CounterpartyUpiId,
    string? MaskedAccountIdentifier,
    string? BankName,
    string? UtrReference,
    DateTimeOffset? TransactionAt,
    string? SourceTimezone);
