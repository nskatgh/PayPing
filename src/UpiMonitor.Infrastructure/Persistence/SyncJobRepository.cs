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
        else if (job.Status == SyncJobStatus.Running
            && job.LeaseExpiresAt is not null
            && job.LeaseExpiresAt > now)
        {
            job.UpdatedAt = now;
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

    public async Task<SyncJob?> TryClaimNextAsync(
        string leaseOwner,
        DateTimeOffset leaseExpiresAt,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidateId = await _dbContext.SyncJobs
                .AsNoTracking()
                .Where(entity => (entity.Status == SyncJobStatus.Pending
                        && (entity.LeaseExpiresAt == null || entity.LeaseExpiresAt <= now))
                    || (entity.Status == SyncJobStatus.Running
                        && (entity.LeaseExpiresAt == null || entity.LeaseExpiresAt <= now)))
                .OrderBy(entity => entity.UpdatedAt)
                .Select(entity => entity.Id)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            if (candidateId == Guid.Empty)
            {
                return null;
            }

            var claimed = await _dbContext.SyncJobs
                .Where(entity => entity.Id == candidateId
                    && ((entity.Status == SyncJobStatus.Pending
                            && (entity.LeaseExpiresAt == null || entity.LeaseExpiresAt <= now))
                        || (entity.Status == SyncJobStatus.Running
                            && (entity.LeaseExpiresAt == null || entity.LeaseExpiresAt <= now))))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(entity => entity.Status, SyncJobStatus.Running)
                        .SetProperty(entity => entity.LeaseOwner, leaseOwner)
                        .SetProperty(entity => entity.LeaseExpiresAt, leaseExpiresAt)
                        .SetProperty(entity => entity.UpdatedAt, now),
                    cancellationToken)
                .ConfigureAwait(false);
            if (claimed == 0)
            {
                continue;
            }

            return await _dbContext.SyncJobs
                .SingleAsync(entity => entity.Id == candidateId, cancellationToken)
                .ConfigureAwait(false);
        }

        return null;
    }

    public async Task CompleteAsync(Guid jobId, DateTimeOffset claimedUpdatedAt, CancellationToken cancellationToken)
    {
        var job = await _dbContext.SyncJobs
            .SingleOrDefaultAsync(entity => entity.Id == jobId, cancellationToken)
            .ConfigureAwait(false);
        if (job is null)
        {
            return;
        }

        await _dbContext.Entry(job).ReloadAsync(cancellationToken).ConfigureAwait(false);
        if (job.Status == SyncJobStatus.Failed)
        {
            return;
        }

        var needsRerun = job.UpdatedAt > claimedUpdatedAt;
        job.Status = needsRerun ? SyncJobStatus.Pending : SyncJobStatus.Succeeded;
        job.LeaseOwner = null;
        job.LeaseExpiresAt = null;
        job.UpdatedAt = _clock.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ReleaseForRetryAsync(Guid jobId, DateTimeOffset retryAt, CancellationToken cancellationToken)
    {
        var job = await _dbContext.SyncJobs
            .SingleOrDefaultAsync(entity => entity.Id == jobId, cancellationToken)
            .ConfigureAwait(false);
        if (job is null)
        {
            return;
        }

        await _dbContext.Entry(job).ReloadAsync(cancellationToken).ConfigureAwait(false);
        if (job.Status == SyncJobStatus.Failed)
        {
            return;
        }

        job.Status = SyncJobStatus.Pending;
        job.LeaseOwner = null;
        job.LeaseExpiresAt = retryAt;
        job.UpdatedAt = _clock.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
