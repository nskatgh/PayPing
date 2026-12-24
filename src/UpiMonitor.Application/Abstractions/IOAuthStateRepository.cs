using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface IOAuthStateRepository
{
    Task AddAsync(OAuthState state, CancellationToken cancellationToken);

    Task<OAuthState?> ConsumeAsync(string stateHash, DateTimeOffset utcNow, CancellationToken cancellationToken);
}
