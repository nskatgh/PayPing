using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class TransactionRepository : ITransactionRepository
{
    private static readonly TimeSpan RefundWindow = TimeSpan.FromDays(14);
    private readonly AppDbContext _dbContext;

    public TransactionRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> EventFingerprintExistsAsync(
        Guid sourceMessageId,
        string eventFingerprint,
        CancellationToken cancellationToken)
    {
        return _dbContext.TransactionEvents.AnyAsync(
            entity => entity.SourceMessageId == sourceMessageId && entity.EventFingerprint == eventFingerprint,
            cancellationToken);
    }

    public Task<Transaction?> FindByUserBankAndUtrAsync(
        Guid userId,
        string bankName,
        string utrReference,
        CancellationToken cancellationToken)
    {
        return _dbContext.Transactions.FirstOrDefaultAsync(
            entity => entity.UserId == userId
                && entity.BankName == bankName
                && entity.UtrReference == utrReference,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Transaction>> FindRefundCandidatesAsync(
        Guid userId,
        string? bankName,
        decimal amount,
        string? maskedAccountIdentifier,
        string? counterpartyName,
        DateTimeOffset? eventAt,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Transactions.Where(entity =>
            entity.UserId == userId
            && entity.Amount == amount
            && entity.Direction == TransactionDirection.Debit
            && entity.CurrentStatus == TransactionStatus.Success);

        if (!string.IsNullOrWhiteSpace(bankName))
        {
            query = query.Where(entity => entity.BankName == bankName);
        }

        if (!string.IsNullOrWhiteSpace(maskedAccountIdentifier))
        {
            query = query.Where(entity => entity.MaskedAccountIdentifier == maskedAccountIdentifier);
        }

        if (!string.IsNullOrWhiteSpace(counterpartyName))
        {
            query = query.Where(entity => entity.CounterpartyName == counterpartyName);
        }

        if (eventAt is not null)
        {
            var from = eventAt.Value - RefundWindow;
            var to = eventAt.Value + RefundWindow;
            query = query.Where(entity => entity.TransactionAt == null || (entity.TransactionAt >= from && entity.TransactionAt <= to));
        }

        return await query.Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsync(
        Transaction transaction,
        TransactionEvent transactionEvent,
        bool isNew,
        CancellationToken cancellationToken)
    {
        if (isNew)
        {
            _dbContext.Transactions.Add(transaction);
        }
        else
        {
            _dbContext.Transactions.Update(transaction);
        }

        _dbContext.TransactionEvents.Add(transactionEvent);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
