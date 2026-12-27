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
}
