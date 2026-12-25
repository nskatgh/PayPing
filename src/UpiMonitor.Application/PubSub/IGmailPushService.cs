namespace UpiMonitor.Application.PubSub;

public interface IGmailPushService
{
    Task<GmailPushAcceptResult> AcceptAsync(string requestBody, CancellationToken cancellationToken);
}
