using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Application.Abstractions;

public interface IGmailApiClient
{
    Task<GmailWatchResult> WatchAsync(string accessToken, string topicName, CancellationToken cancellationToken);

    Task StopWatchAsync(string accessToken, CancellationToken cancellationToken);
}
