using UpiMonitor.Domain.Entities;
using UpiMonitor.Parsers;

namespace UpiMonitor.Application.Transactions;

public interface ITransactionPersistenceService
{
    Task PersistAsync(
        GmailAccount account,
        IngestedMessage message,
        ParseResult parseResult,
        CancellationToken cancellationToken);
}
