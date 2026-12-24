namespace UpiMonitor.Application.Gmail;

public sealed record GmailConnectSession(string AuthorizationUrl, DateTimeOffset ExpiresAt);
