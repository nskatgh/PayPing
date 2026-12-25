namespace UpiMonitor.Application.Gmail;

public interface IGmailConnectionService
{
    Task DisconnectAsync(Guid userId, CancellationToken cancellationToken);
}
