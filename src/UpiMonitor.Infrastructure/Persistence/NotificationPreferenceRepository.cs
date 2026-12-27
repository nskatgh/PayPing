using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Infrastructure.Persistence;

internal sealed class NotificationPreferenceRepository : INotificationPreferenceRepository
{
    private readonly AppDbContext _dbContext;

    public NotificationPreferenceRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<NotificationPreference?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _dbContext.NotificationPreferences
            .FirstOrDefaultAsync(entity => entity.UserId == userId, cancellationToken);
    }

    public async Task SaveAsync(NotificationPreference preference, bool isNew, CancellationToken cancellationToken)
    {
        if (isNew)
        {
            _dbContext.NotificationPreferences.Add(preference);
        }
        else
        {
            _dbContext.NotificationPreferences.Update(preference);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
