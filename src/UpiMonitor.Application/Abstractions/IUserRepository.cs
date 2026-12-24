using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> FindByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
