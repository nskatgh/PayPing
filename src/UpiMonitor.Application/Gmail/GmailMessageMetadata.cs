namespace UpiMonitor.Application.Gmail;

public sealed record GmailMessageMetadata(
    string MessageId,
    string? ThreadId,
    DateTimeOffset? InternalDate,
    string? From,
    string? Subject);
