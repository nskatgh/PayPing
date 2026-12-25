namespace UpiMonitor.Application.Gmail;

public sealed record GmailMessageListPage(
    IReadOnlyList<string> MessageIds,
    string? NextPageToken);
