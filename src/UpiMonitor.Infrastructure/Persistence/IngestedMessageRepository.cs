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
}
