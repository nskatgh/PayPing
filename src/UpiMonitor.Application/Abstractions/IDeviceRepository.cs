using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Abstractions;

public interface IDeviceRepository
{
    Task<Device?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<Device?> FindByIdForUserAsync(Guid userId, Guid deviceId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Device>> ListActiveByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveAsync(Device device, bool isNew, CancellationToken cancellationToken);
}
