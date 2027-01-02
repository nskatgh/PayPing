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

    public async Task<IReadOnlyList<Transaction>> FindFallbackCandidatesAsync(
        Guid userId,
        string bankName,
        decimal amount,
        TransactionDirection direction,
        string maskedAccountIdentifier,
        string? counterpartyName,
        DateTimeOffset dayStartInclusive,
        DateTimeOffset dayEndExclusive,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Transactions.Where(entity =>
            entity.UserId == userId
            && entity.BankName == bankName
            && entity.Amount == amount
            && entity.Direction == direction
            && entity.MaskedAccountIdentifier == maskedAccountIdentifier
            && entity.UtrReference == null
            && entity.TransactionAt != null
            && entity.TransactionAt >= dayStartInclusive
            && entity.TransactionAt < dayEndExclusive);

        if (!string.IsNullOrWhiteSpace(counterpartyName))
        {
            query = query.Where(entity =>
                entity.CounterpartyName == null || entity.CounterpartyName == counterpartyName);
        }
        else
        {
            query = query.Where(entity => entity.CounterpartyName == null);
        }

        return await query.Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsync(
        Transaction transaction,
        TransactionEvent transactionEvent,
        bool isNew,
        IReadOnlyList<NotificationOutboxItem> outboxItems,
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
        foreach (var outboxItem in outboxItems)
        {
            _dbContext.NotificationOutbox.Add(outboxItem);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Transaction>> ListForUserAsync(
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
        CancellationToken cancellationToken)
    {
        var query = ApplyUserFilters(_dbContext.Transactions.AsNoTracking(), userId, from, to, direction, status, bank, search);

        if (cursorSortAt is not null && cursorId is not null)
        {
            var sortAt = cursorSortAt.Value;
            var id = cursorId.Value;
            query = query.Where(entity =>
                (entity.TransactionAt ?? entity.FirstDetectedAt) < sortAt
                || ((entity.TransactionAt ?? entity.FirstDetectedAt) == sortAt && entity.Id < id));
        }

        return await query
            .OrderByDescending(entity => entity.TransactionAt ?? entity.FirstDetectedAt)
            .ThenByDescending(entity => entity.Id)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<Transaction?> GetByIdForUserAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken)
    {
        return _dbContext.Transactions
            .AsNoTracking()
            .Include(entity => entity.Events)
            .ThenInclude(entity => entity.SourceMessage)
            .FirstOrDefaultAsync(
                entity => entity.UserId == userId && entity.Id == transactionId,
                cancellationToken);
    }

    public async Task<DashboardTotals> SummarizeForUserAsync(
        Guid userId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var query = ApplyUserFilters(
            _dbContext.Transactions.AsNoTracking(),
            userId,
            from,
            to,
            direction: null,
            status: null,
            bank: null,
            search: null);

        var creditTotal = await query
            .Where(entity => entity.Direction == TransactionDirection.Credit)
            .SumAsync(entity => entity.Amount ?? 0m, cancellationToken)
            .ConfigureAwait(false);
        var debitTotal = await query
            .Where(entity => entity.Direction == TransactionDirection.Debit)
            .SumAsync(entity => entity.Amount ?? 0m, cancellationToken)
            .ConfigureAwait(false);
        var creditCount = await query
            .CountAsync(entity => entity.Direction == TransactionDirection.Credit, cancellationToken)
            .ConfigureAwait(false);
        var debitCount = await query
            .CountAsync(entity => entity.Direction == TransactionDirection.Debit, cancellationToken)
            .ConfigureAwait(false);

        return new DashboardTotals(creditTotal, debitTotal, creditCount, debitCount);
    }

    private static IQueryable<Transaction> ApplyUserFilters(
        IQueryable<Transaction> query,
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        TransactionDirection? direction,
        TransactionStatus? status,
        string? bank,
        string? search)
    {
        query = query.Where(entity => entity.UserId == userId);

        if (from is not null)
        {
            query = query.Where(entity => (entity.TransactionAt ?? entity.FirstDetectedAt) >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(entity => (entity.TransactionAt ?? entity.FirstDetectedAt) <= to.Value);
        }

        if (direction is not null)
        {
            query = query.Where(entity => entity.Direction == direction.Value);
        }

        if (status is not null)
        {
            query = query.Where(entity => entity.CurrentStatus == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(bank))
        {
            var bankName = bank.Trim();
            query = query.Where(entity => entity.BankName != null && EF.Functions.ILike(entity.BankName, bankName));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = $"%{term}%";
            if (decimal.TryParse(term, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount))
            {
                query = query.Where(entity =>
                    entity.Amount == amount
                    || (entity.CounterpartyName != null && EF.Functions.ILike(entity.CounterpartyName, pattern))
                    || (entity.UtrReference != null && EF.Functions.ILike(entity.UtrReference, pattern)));
            }
            else
            {
                query = query.Where(entity =>
                    (entity.CounterpartyName != null && EF.Functions.ILike(entity.CounterpartyName, pattern))
                    || (entity.UtrReference != null && EF.Functions.ILike(entity.UtrReference, pattern)));
            }
        }

        return query;
    }
}
