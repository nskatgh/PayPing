using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Transactions;

public sealed class TransactionQueryService : ITransactionQueryService
{
    public const string Provenance = "Detected from bank email";
    public const string DashboardDescription =
        "Totals of detected transactions imported from bank email. These are not account balances.";

    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;
    private static readonly TimeSpan DefaultDashboardRange = TimeSpan.FromDays(30);
    private static readonly TimeSpan MaxDashboardRange = TimeSpan.FromDays(366);

    private readonly ITransactionRepository _transactions;
    private readonly IEnvelopeEncryptor _encryptor;
    private readonly IClock _clock;

    public TransactionQueryService(
        ITransactionRepository transactions,
        IEnvelopeEncryptor encryptor,
        IClock clock)
    {
        _transactions = transactions;
        _encryptor = encryptor;
        _clock = clock;
    }

    public async Task<TransactionQueryOutcome<TransactionListResult>> ListAsync(
        Guid userId,
        TransactionListQuery query,
        CancellationToken cancellationToken)
    {
        var limit = query.Limit <= 0 ? DefaultLimit : query.Limit;
        if (limit > MaxLimit)
        {
            return TransactionQueryOutcome<TransactionListResult>.Fail(
                "Invalid limit",
                "Limit must be between 1 and 100.");
        }

        if (query.From is not null && query.To is not null && query.From > query.To)
        {
            return TransactionQueryOutcome<TransactionListResult>.Fail(
                "Invalid date range",
                "The start of the date range must be on or before the end.");
        }

        DateTimeOffset? cursorSortAt = null;
        Guid? cursorId = null;
        if (!string.IsNullOrWhiteSpace(query.Cursor))
        {
            if (!TransactionCursor.TryDecode(query.Cursor, out var decodedSortAt, out var decodedId))
            {
                return TransactionQueryOutcome<TransactionListResult>.Fail(
                    "Invalid cursor",
                    "The pagination cursor is invalid.");
            }

            cursorSortAt = decodedSortAt;
            cursorId = decodedId;
        }

        var rows = await _transactions
            .ListForUserAsync(
                userId,
                query.From,
                query.To,
                query.Direction,
                query.Status,
                query.Bank,
                query.Search,
                cursorSortAt,
                cursorId,
                limit + 1,
                cancellationToken)
            .ConfigureAwait(false);

        var page = rows.Take(limit).Select(ToListItem).ToList();
        string? nextCursor = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            nextCursor = TransactionCursor.Encode(SortAt(last), last.Id);
        }

        return TransactionQueryOutcome<TransactionListResult>.Ok(new TransactionListResult(page, nextCursor));
    }

    public async Task<TransactionDetail?> GetAsync(
        Guid userId,
        Guid transactionId,
        CancellationToken cancellationToken)
    {
        var transaction = await _transactions
            .GetByIdForUserAsync(userId, transactionId, cancellationToken)
            .ConfigureAwait(false);
        if (transaction is null)
        {
            return null;
        }

        var events = transaction.Events
            .OrderBy(entity => entity.EventAt ?? entity.CreatedAt)
            .ThenBy(entity => entity.CreatedAt)
            .Select(entity => new TransactionEventItem(
                entity.Id,
                entity.EventType,
                entity.EventStatus,
                entity.Amount,
                entity.EventAt,
                entity.ParserName,
                entity.ParserVersion,
                entity.Confidence,
                entity.SourceMessage?.GmailMessageId,
                entity.SourceMessage?.InternalDate,
                entity.CreatedAt))
            .ToList();

        return new TransactionDetail(
            transaction.Id,
            transaction.Direction,
            transaction.Amount,
            transaction.Currency,
            transaction.CurrentStatus,
            transaction.CounterpartyName,
            DecryptUpi(transaction.CounterpartyUpiIdEncrypted),
            transaction.MaskedAccountIdentifier,
            transaction.BankName,
            transaction.UtrReference,
            transaction.TransactionAt,
            transaction.FirstDetectedAt,
            transaction.LastUpdatedAt,
            transaction.Confidence,
            Provenance,
            events);
    }

    public async Task<TransactionQueryOutcome<DashboardSummary>> GetDashboardSummaryAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var rangeEnd = (to ?? _clock.UtcNow).ToUniversalTime();
        var rangeStart = (from ?? rangeEnd - DefaultDashboardRange).ToUniversalTime();
        if (rangeStart > rangeEnd)
        {
            return TransactionQueryOutcome<DashboardSummary>.Fail(
                "Invalid date range",
                "The start of the date range must be on or before the end.");
        }

        if (rangeEnd - rangeStart > MaxDashboardRange)
        {
            return TransactionQueryOutcome<DashboardSummary>.Fail(
                "Invalid date range",
                "The date range cannot exceed 366 days.");
        }

        var totals = await _transactions
            .SummarizeForUserAsync(userId, rangeStart, rangeEnd, cancellationToken)
            .ConfigureAwait(false);

        return TransactionQueryOutcome<DashboardSummary>.Ok(new DashboardSummary(
            rangeStart,
            rangeEnd,
            "INR",
            totals.DetectedCreditTotal,
            totals.DetectedDebitTotal,
            totals.DetectedCreditCount,
            totals.DetectedDebitCount,
            DashboardDescription));
    }

    private TransactionListItem ToListItem(Transaction transaction)
    {
        return new TransactionListItem(
            transaction.Id,
            transaction.Direction,
            transaction.Amount,
            transaction.Currency,
            transaction.CurrentStatus,
            transaction.CounterpartyName,
            DecryptUpi(transaction.CounterpartyUpiIdEncrypted),
            transaction.MaskedAccountIdentifier,
            transaction.BankName,
            transaction.UtrReference,
            transaction.TransactionAt,
            transaction.FirstDetectedAt,
            transaction.LastUpdatedAt,
            transaction.Confidence,
            Provenance);
    }

    private string? DecryptUpi(byte[]? encrypted)
    {
        if (encrypted is null || encrypted.Length == 0)
        {
            return null;
        }

        try
        {
            return _encryptor.Decrypt(encrypted, _encryptor.KeyVersion);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    internal static DateTimeOffset SortAt(Transaction transaction)
    {
        return transaction.TransactionAt ?? transaction.FirstDetectedAt;
    }
}
