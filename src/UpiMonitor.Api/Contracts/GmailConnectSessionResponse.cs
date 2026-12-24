namespace UpiMonitor.Api.Contracts;

public sealed record GmailConnectSessionResponse(string AuthorizationUrl, DateTimeOffset ExpiresAt);
