namespace UpiMonitor.Application.Gmail;

public sealed record GmailHistoryPage(
    IReadOnlyList<string> AddedMessageIds,
    string? NextPageToken,
    string HistoryId);
