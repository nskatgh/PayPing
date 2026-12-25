using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Transactions;

public sealed record TransactionListQuery(
    DateTimeOffset? From,
    DateTimeOffset? To,
    TransactionDirection? Direction,
    TransactionStatus? Status,
    string? Bank,
    string? Search,
    string? Cursor,
    int Limit);

public sealed record TransactionListItem(
    Guid Id,
    TransactionDirection Direction,
    decimal? Amount,
    string Currency,
    TransactionStatus Status,
    string? CounterpartyName,
    string? CounterpartyUpiId,
    string? MaskedAccountIdentifier,
    string? BankName,
    string? UtrReference,
    DateTimeOffset? TransactionAt,
    DateTimeOffset FirstDetectedAt,
    DateTimeOffset LastUpdatedAt,
    decimal? Confidence,
    string Provenance);

public sealed record TransactionListResult(
    IReadOnlyList<TransactionListItem> Items,
    string? NextCursor);

public sealed record TransactionEventItem(
    Guid Id,
    TransactionEventType EventType,
    TransactionStatus EventStatus,
    decimal? Amount,
    DateTimeOffset? EventAt,
    string ParserName,
    string ParserVersion,
    decimal? Confidence,
    string? SourceGmailMessageId,
    DateTimeOffset? SourceReceivedAt,
    DateTimeOffset CreatedAt);

public sealed record TransactionDetail(
    Guid Id,
    TransactionDirection Direction,
    decimal? Amount,
    string Currency,
    TransactionStatus Status,
    string? CounterpartyName,
    string? CounterpartyUpiId,
    string? MaskedAccountIdentifier,
    string? BankName,
    string? UtrReference,
    DateTimeOffset? TransactionAt,
    DateTimeOffset FirstDetectedAt,
    DateTimeOffset LastUpdatedAt,
    decimal? Confidence,
    string Provenance,
    IReadOnlyList<TransactionEventItem> Events);

public sealed record DashboardSummary(
    DateTimeOffset From,
    DateTimeOffset To,
    string Currency,
    decimal DetectedCreditTotal,
    decimal DetectedDebitTotal,
    int DetectedCreditCount,
    int DetectedDebitCount,
    string Description);

public sealed record TransactionQueryError(string Title, string Detail);

public sealed record TransactionQueryOutcome<T>(T? Value, TransactionQueryError? Error)
{
    public static TransactionQueryOutcome<T> Ok(T value) => new(value, null);

    public static TransactionQueryOutcome<T> Fail(string title, string detail) => new(default, new TransactionQueryError(title, detail));
}
