using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class OAuthStateRepository : IOAuthStateRepository
{
    private readonly AppDbContext _dbContext;

    public OAuthStateRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(OAuthState state, CancellationToken cancellationToken)
    {
        _dbContext.OAuthStates.Add(state);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<OAuthState?> ConsumeAsync(string stateHash, DateTimeOffset utcNow, CancellationToken cancellationToken)
    {
        var updated = await _dbContext.OAuthStates
            .Where(state => state.StateHash == stateHash && state.ConsumedAt == null && state.ExpiresAt > utcNow)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(state => state.ConsumedAt, utcNow),
                cancellationToken)
            .ConfigureAwait(false);

        if (updated != 1)
        {
            return null;
        }

        return await _dbContext.OAuthStates
            .AsNoTracking()
            .SingleOrDefaultAsync(state => state.StateHash == stateHash, cancellationToken)
            .ConfigureAwait(false);
    }
}
