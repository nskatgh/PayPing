using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class SyncJobRepository : ISyncJobRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IClock _clock;

    public SyncJobRepository(AppDbContext dbContext, IClock clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task EnqueueAsync(Guid gmailAccountId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var job = await _dbContext.SyncJobs
            .SingleOrDefaultAsync(entity => entity.GmailAccountId == gmailAccountId, cancellationToken)
            .ConfigureAwait(false);
        if (job is null)
        {
            _dbContext.SyncJobs.Add(new SyncJob
            {
                Id = Guid.NewGuid(),
                GmailAccountId = gmailAccountId,
                Status = SyncJobStatus.Pending,
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        else
        {
            job.Status = SyncJobStatus.Pending;
            job.LeaseOwner = null;
            job.LeaseExpiresAt = null;
            job.UpdatedAt = now;
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CancelPendingAsync(Guid gmailAccountId, CancellationToken cancellationToken)
    {
        var job = await _dbContext.SyncJobs
            .SingleOrDefaultAsync(entity => entity.GmailAccountId == gmailAccountId, cancellationToken)
            .ConfigureAwait(false);
        if (job is null)
        {
            return;
        }

        job.Status = SyncJobStatus.Failed;
        job.LeaseOwner = null;
        job.LeaseExpiresAt = null;
        job.UpdatedAt = _clock.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<SyncJob?> FindByGmailAccountIdAsync(Guid gmailAccountId, CancellationToken cancellationToken)
    {
        return _dbContext.SyncJobs
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.GmailAccountId == gmailAccountId, cancellationToken);
    }
}
