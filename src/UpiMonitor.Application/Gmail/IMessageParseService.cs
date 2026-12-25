using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Application.Gmail;

public interface IMessageParseService
{
    Task ParsePendingAsync(GmailAccount account, string accessToken, CancellationToken cancellationToken);
}
