using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class IngestedMessageRepository : IIngestedMessageRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IClock _clock;

    public IngestedMessageRepository(AppDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public Task<bool> ExistsAsync(
        Guid gmailAccountId,
        string gmailMessageId,
        CancellationToken cancellationToken)
    {
        return _dbContext.IngestedMessages.AnyAsync(
            entity => entity.GmailAccountId == gmailAccountId && entity.GmailMessageId == gmailMessageId,
            cancellationToken);
    }

    public async Task UpsertReceivedAsync(
        Guid gmailAccountId,
        GmailMessageMetadata metadata,
        CancellationToken cancellationToken)
    {
        var existing = await _dbContext.IngestedMessages
            .SingleOrDefaultAsync(
                entity => entity.GmailAccountId == gmailAccountId && entity.GmailMessageId == metadata.MessageId,
                cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return;
        }

        _dbContext.IngestedMessages.Add(new IngestedMessage
        {
            Id = Guid.NewGuid(),
            GmailAccountId = gmailAccountId,
            GmailMessageId = metadata.MessageId,
            GmailThreadId = metadata.ThreadId,
            InternalDate = metadata.InternalDate,
            SenderDomain = GmailMessageFingerprint.SenderDomain(metadata.From),
            SubjectFingerprint = GmailMessageFingerprint.Hash(metadata.Subject),
            Classification = MessageClassification.Unknown,
            ProcessingStatus = MessageProcessingStatus.Received,
            CreatedAt = _clock.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IngestedMessage>> FindPendingParseAsync(
        Guid gmailAccountId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.IngestedMessages
            .Where(entity => entity.GmailAccountId == gmailAccountId
                && (entity.ProcessingStatus == MessageProcessingStatus.Received
                    || (entity.ProcessingStatus == MessageProcessingStatus.Parsed
                        && !entity.TransactionEvents.Any())))
            .OrderBy(entity => entity.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<int> RequeueIgnoredWithoutFailureAsync(
        Guid gmailAccountId,
        CancellationToken cancellationToken)
    {
        var ignored = await _dbContext.IngestedMessages
            .Where(entity => entity.GmailAccountId == gmailAccountId
                && entity.ProcessingStatus == MessageProcessingStatus.Ignored
                && entity.FailureCode == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var message in ignored)
        {
            message.ProcessingStatus = MessageProcessingStatus.Received;
            message.ProcessedAt = null;
        }

        if (ignored.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return ignored.Count;
    }

    public async Task<int> RequeueOutdatedParserResultsAsync(
        Guid gmailAccountId,
        IReadOnlyDictionary<string, string> currentParserVersions,
        CancellationToken cancellationToken)
    {
        var ignored = await _dbContext.IngestedMessages
            .Where(entity => entity.GmailAccountId == gmailAccountId
                && (entity.ProcessingStatus == MessageProcessingStatus.Ignored
                    || entity.ProcessingStatus == MessageProcessingStatus.ReviewRequired)
                && entity.ParserName != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var requeued = 0;
        foreach (var message in ignored)
        {
            if (message.ParserName is null
                || !currentParserVersions.TryGetValue(message.ParserName, out var currentVersion)
                || string.Equals(message.ParserVersion, currentVersion, StringComparison.Ordinal))
            {
                continue;
            }

            message.ProcessingStatus = MessageProcessingStatus.Received;
            message.ProcessedAt = null;
            requeued++;
        }

        if (requeued > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return requeued;
    }

    public async Task<int> RequeueIgnoredFromSupportedSendersAsync(
        Guid gmailAccountId,
        IReadOnlyCollection<string> supportedSenderDomains,
        CancellationToken cancellationToken)
    {
        if (supportedSenderDomains.Count == 0)
        {
            return 0;
        }

        var ignored = await _dbContext.IngestedMessages
            .Where(entity => entity.GmailAccountId == gmailAccountId
                && entity.ProcessingStatus == MessageProcessingStatus.Ignored
                && entity.ParserName == null
                && entity.SenderDomain != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var requeued = 0;
        foreach (var message in ignored)
        {
            if (!DomainMatches(message.SenderDomain, supportedSenderDomains))
            {
                continue;
            }

            message.ProcessingStatus = MessageProcessingStatus.Received;
            message.ProcessedAt = null;
            requeued++;
        }

        if (requeued > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return requeued;
    }

    public async Task SaveParseResultAsync(
        Guid messageId,
        MessageClassification classification,
        MessageProcessingStatus processingStatus,
        string? parserName,
        string? parserVersion,
        string? failureCode,
        CancellationToken cancellationToken)
    {
        var message = await _dbContext.IngestedMessages
            .SingleOrDefaultAsync(entity => entity.Id == messageId, cancellationToken)
            .ConfigureAwait(false);
        if (message is null)
        {
            return;
        }

        message.Classification = classification;
        message.ProcessingStatus = processingStatus;
        message.ParserName = parserName;
        message.ParserVersion = parserVersion;
        message.FailureCode = failureCode;
        message.ProcessedAt = _clock.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static bool DomainMatches(string? domain, IReadOnlyCollection<string> allowedDomains)
    {
        if (string.IsNullOrWhiteSpace(domain))
        {
            return false;
        }

        foreach (var allowed in allowedDomains)
        {
            if (domain.Equals(allowed, StringComparison.OrdinalIgnoreCase)
                || domain.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
