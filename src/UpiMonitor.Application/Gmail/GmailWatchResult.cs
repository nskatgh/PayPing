namespace UpiMonitor.Application.Gmail;

public sealed record GmailWatchResult(string HistoryId, DateTimeOffset Expiration);
