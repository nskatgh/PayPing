using UpiMonitor.Domain.Entities;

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

    Task SaveAsync(Transaction transaction, TransactionEvent transactionEvent, bool isNew, CancellationToken cancellationToken);
}
