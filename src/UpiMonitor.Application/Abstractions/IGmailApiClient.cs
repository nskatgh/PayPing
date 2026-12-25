using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Application.Abstractions;

public interface IGmailApiClient
{
    Task<GmailWatchResult> WatchAsync(string accessToken, string topicName, CancellationToken cancellationToken);

    Task StopWatchAsync(string accessToken, CancellationToken cancellationToken);

    Task<GmailProfile> GetProfileAsync(string accessToken, CancellationToken cancellationToken);

    Task<GmailHistoryPage> ListHistoryAsync(
        string accessToken,
        string startHistoryId,
        string? pageToken,
        CancellationToken cancellationToken);

    Task<GmailMessageListPage> ListMessagesAsync(
        string accessToken,
        string query,
        string? pageToken,
        CancellationToken cancellationToken);

    Task<GmailMessageMetadata?> GetMessageMetadataAsync(
        string accessToken,
        string messageId,
        CancellationToken cancellationToken);

    Task<GmailMessageContent?> GetMessageContentAsync(
        string accessToken,
        string messageId,
        CancellationToken cancellationToken);
}
