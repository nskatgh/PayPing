namespace UpiMonitor.Application.Gmail;

public sealed record GmailMessageContent(
    string MessageId,
    string? ThreadId,
    DateTimeOffset? InternalDate,
    string? From,
    string? Subject,
    string BodyText);
