using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Transactions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Parsers;

namespace UpiMonitor.Application.Gmail;

public sealed class MessageParseService : IMessageParseService
{
    private readonly IIngestedMessageRepository _messages;
    private readonly IGmailApiClient _gmailApiClient;
    private readonly IMessageClassifier _classifier;
    private readonly IParserRegistry _registry;
    private readonly ITransactionPersistenceService _transactionPersistence;

    public MessageParseService(
        IIngestedMessageRepository messages,
        IGmailApiClient gmailApiClient,
        IMessageClassifier classifier,
        IParserRegistry registry,
        ITransactionPersistenceService transactionPersistence)
    {
        _messages = messages;
        _gmailApiClient = gmailApiClient;
        _classifier = classifier;
        _registry = registry;
        _transactionPersistence = transactionPersistence;
    }

    public async Task ParsePendingAsync(GmailAccount account, string accessToken, CancellationToken cancellationToken)
    {
        var pending = await _messages.FindPendingParseAsync(account.Id, cancellationToken).ConfigureAwait(false);
        foreach (var message in pending)
        {
            await ParseOneAsync(account, message, accessToken, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ParseOneAsync(
        GmailAccount account,
        IngestedMessage message,
        string accessToken,
        CancellationToken cancellationToken)
    {
        var content = await _gmailApiClient
            .GetMessageContentAsync(accessToken, message.GmailMessageId, cancellationToken)
            .ConfigureAwait(false);
        if (content is null)
        {
            await _messages.SaveParseResultAsync(
                    message.Id,
                    MessageClassification.Unknown,
                    MessageProcessingStatus.Failed,
                    null,
                    null,
                    "message_missing",
                    cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        var email = new EmailMessage(
            content.MessageId,
            content.From,
            content.Subject,
            content.BodyText,
            content.InternalDate);
        var classification = _classifier.Classify(email);
        if (classification == MessageClassification.NonTransaction)
        {
            await _messages.SaveParseResultAsync(
                    message.Id,
                    classification,
                    MessageProcessingStatus.Ignored,
                    null,
                    null,
                    null,
                    cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        var parser = _registry.Select(email);
        if (parser is null)
        {
            await _messages.SaveParseResultAsync(
                    message.Id,
                    MessageClassification.Unknown,
                    MessageProcessingStatus.ReviewRequired,
                    null,
                    null,
                    "unsupported_sender",
                    cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        var result = parser.Parse(email);
        if (result.Classification == MessageClassification.Transaction
            && !result.RequiresReview
            && !result.Unsupported)
        {
            await _transactionPersistence.PersistAsync(account, message, result, cancellationToken).ConfigureAwait(false);
        }

        var status = result.RequiresReview || result.Unsupported
            ? MessageProcessingStatus.ReviewRequired
            : result.Classification == MessageClassification.NonTransaction
                ? MessageProcessingStatus.Ignored
                : MessageProcessingStatus.Parsed;
        var failureCode = status == MessageProcessingStatus.ReviewRequired
            ? result.Warnings.FirstOrDefault() ?? "review_required"
            : null;

        await _messages.SaveParseResultAsync(
                message.Id,
                result.Classification,
                status,
                result.ParserName,
                result.ParserVersion,
                failureCode,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
