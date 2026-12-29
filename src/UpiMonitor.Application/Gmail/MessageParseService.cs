using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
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
    private readonly GmailOptions _gmailOptions;

    public MessageParseService(
        IIngestedMessageRepository messages,
        IGmailApiClient gmailApiClient,
        IMessageClassifier classifier,
        IParserRegistry registry,
        ITransactionPersistenceService transactionPersistence,
        IOptions<GmailOptions> gmailOptions)
    {
        _messages = messages;
        _gmailApiClient = gmailApiClient;
        _classifier = classifier;
        _registry = registry;
        _transactionPersistence = transactionPersistence;
        _gmailOptions = gmailOptions.Value;
    }

    public async Task ParsePendingAsync(GmailAccount account, string accessToken, CancellationToken cancellationToken)
    {
        if (_gmailOptions.AllowForwardedBankMail)
        {
            await _messages.RequeueIgnoredWithoutFailureAsync(account.Id, cancellationToken).ConfigureAwait(false);
        }

        var parserVersions = _registry.Parsers.ToDictionary(
            parser => parser.ParserName,
            parser => parser.Version,
            StringComparer.Ordinal);
        await _messages
            .RequeueOutdatedParserResultsAsync(account.Id, parserVersions, cancellationToken)
            .ConfigureAwait(false);

        var supportedDomains = _registry.Parsers
            .SelectMany(parser => parser.SenderDomains)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        await _messages
            .RequeueIgnoredFromSupportedSendersAsync(account.Id, supportedDomains, cancellationToken)
            .ConfigureAwait(false);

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
        if (_gmailOptions.AllowForwardedBankMail)
        {
            email = ForwardedBankMail.TryRewrite(email, _registry) ?? email;
        }

        var classification = _classifier.Classify(email);
        if (classification == MessageClassification.NonTransaction)
        {
            await _messages.SaveParseResultAsync(
                    message.Id,
                    classification,
                    MessageProcessingStatus.Ignored,
                    null,
                    null,
                    _gmailOptions.AllowForwardedBankMail ? "not_bank_sender" : null,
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
            : status == MessageProcessingStatus.Ignored
                ? "template_unrecognized"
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
