namespace UpiMonitor.Parsers;

public sealed record EmailMessage(
    string SourceMessageId,
    string? From,
    string? Subject,
    string BodyText,
    DateTimeOffset? ReceivedAt);
