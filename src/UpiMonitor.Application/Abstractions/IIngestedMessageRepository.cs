using UpiMonitor.Application.Gmail;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Abstractions;

public interface IIngestedMessageRepository
{
    Task<bool> ExistsAsync(
        Guid gmailAccountId,
        string gmailMessageId,
        CancellationToken cancellationToken);

    Task UpsertReceivedAsync(
        Guid gmailAccountId,
        GmailMessageMetadata metadata,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<IngestedMessage>> FindPendingParseAsync(
        Guid gmailAccountId,
        CancellationToken cancellationToken);

    Task<int> RequeueIgnoredWithoutFailureAsync(
        Guid gmailAccountId,
        CancellationToken cancellationToken);

    Task<int> RequeueOutdatedParserResultsAsync(
        Guid gmailAccountId,
        IReadOnlyDictionary<string, string> currentParserVersions,
        CancellationToken cancellationToken);

    Task<int> RequeueIgnoredFromSupportedSendersAsync(
        Guid gmailAccountId,
        IReadOnlyCollection<string> supportedSenderDomains,
        CancellationToken cancellationToken);

    Task SaveParseResultAsync(
        Guid messageId,
        MessageClassification classification,
        MessageProcessingStatus processingStatus,
        string? parserName,
        string? parserVersion,
        string? failureCode,
        CancellationToken cancellationToken);
}
