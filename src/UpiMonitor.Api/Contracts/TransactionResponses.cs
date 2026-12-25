namespace UpiMonitor.Api.Contracts;

public sealed record TransactionListResponse(
    IReadOnlyList<TransactionListItemResponse> Items,
    string? NextCursor);

public sealed record TransactionListItemResponse(
    Guid Id,
    string Direction,
    decimal? Amount,
    string Currency,
    string Status,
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

public sealed record TransactionDetailResponse(
    Guid Id,
    string Direction,
    decimal? Amount,
    string Currency,
    string Status,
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
    IReadOnlyList<TransactionEventResponse> Events);

public sealed record TransactionEventResponse(
    Guid Id,
    string EventType,
    string EventStatus,
    decimal? Amount,
    DateTimeOffset? EventAt,
    string ParserName,
    string ParserVersion,
    decimal? Confidence,
    string? SourceGmailMessageId,
    DateTimeOffset? SourceReceivedAt,
    DateTimeOffset CreatedAt);

public sealed record DashboardSummaryResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    string Currency,
    decimal DetectedCreditTotal,
    decimal DetectedDebitTotal,
    int DetectedCreditCount,
    int DetectedDebitCount,
    string Description);
