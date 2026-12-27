using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> FindByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken);

    Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
