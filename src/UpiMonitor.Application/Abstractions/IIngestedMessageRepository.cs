using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Application.Abstractions;

public interface IIngestedMessageRepository
{
    Task UpsertReceivedAsync(
        Guid gmailAccountId,
        GmailMessageMetadata metadata,
        CancellationToken cancellationToken);
}
