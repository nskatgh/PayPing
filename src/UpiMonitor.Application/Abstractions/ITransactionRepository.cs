using UpiMonitor.Application.Transactions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Abstractions;

public interface ITransactionRepository
{
    Task<bool> EventFingerprintExistsAsync(
        Guid sourceMessageId,
        string eventFingerprint,
        CancellationToken cancellationToken);

    Task<Transaction?> FindByUserBankAndUtrAsync(
        Guid userId,
        string bankName,
        string utrReference,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Transaction>> FindRefundCandidatesAsync(
        Guid userId,
        string? bankName,
        decimal amount,
        string? maskedAccountIdentifier,
        string? counterpartyName,
        DateTimeOffset? eventAt,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Transaction>> FindFallbackCandidatesAsync(
        Guid userId,
        string bankName,
        decimal amount,
        TransactionDirection direction,
        string maskedAccountIdentifier,
        string? counterpartyName,
        DateTimeOffset dayStartInclusive,
        DateTimeOffset dayEndExclusive,
        CancellationToken cancellationToken);

    Task SaveAsync(
        Transaction transaction,
        TransactionEvent transactionEvent,
        bool isNew,
        IReadOnlyList<NotificationOutboxItem> outboxItems,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Transaction>> ListForUserAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        TransactionDirection? direction,
        TransactionStatus? status,
        string? bank,
        string? search,
        DateTimeOffset? cursorSortAt,
        Guid? cursorId,
        int take,
        CancellationToken cancellationToken);

    Task<Transaction?> GetByIdForUserAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken);

    Task<DashboardTotals> SummarizeForUserAsync(
        Guid userId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken);
}

public sealed record DashboardTotals(
    decimal DetectedCreditTotal,
    decimal DetectedDebitTotal,
    int DetectedCreditCount,
    int DetectedDebitCount);
