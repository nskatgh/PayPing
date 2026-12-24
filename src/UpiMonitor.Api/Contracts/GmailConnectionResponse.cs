namespace UpiMonitor.Api.Contracts;

public sealed record GmailConnectionResponse(
    string Status,
    string? GmailAddress,
    IReadOnlyList<string> GrantedScopes);
