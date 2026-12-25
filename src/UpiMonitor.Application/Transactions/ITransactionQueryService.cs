namespace UpiMonitor.Application.Transactions;

public interface ITransactionQueryService
{
    Task<TransactionQueryOutcome<TransactionListResult>> ListAsync(
        Guid userId,
        TransactionListQuery query,
        CancellationToken cancellationToken);

    Task<TransactionDetail?> GetAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken);

    Task<TransactionQueryOutcome<DashboardSummary>> GetDashboardSummaryAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken);
}
