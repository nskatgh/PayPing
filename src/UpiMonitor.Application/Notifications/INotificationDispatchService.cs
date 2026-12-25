namespace UpiMonitor.Application.Notifications;

public interface INotificationDispatchService
{
    Task<int> ProcessDueAsync(CancellationToken cancellationToken);
}
