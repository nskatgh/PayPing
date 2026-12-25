using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class DeviceRepository : IDeviceRepository
{
    private readonly AppDbContext _dbContext;

    public DeviceRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Device?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        return _dbContext.Devices.FirstOrDefaultAsync(entity => entity.TokenHash == tokenHash, cancellationToken);
    }

    public Task<Device?> FindByIdForUserAsync(Guid userId, Guid deviceId, CancellationToken cancellationToken)
    {
        return _dbContext.Devices.FirstOrDefaultAsync(
            entity => entity.Id == deviceId && entity.UserId == userId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Device>> ListActiveByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _dbContext.Devices
            .AsNoTracking()
            .Where(entity => entity.UserId == userId && entity.Status == DeviceStatus.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SaveAsync(Device device, bool isNew, CancellationToken cancellationToken)
    {
        if (isNew)
        {
            _dbContext.Devices.Add(device);
        }
        else
        {
            _dbContext.Devices.Update(device);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
