namespace UpiMonitor.Application.Gmail;

public sealed record GmailConnectionStatusResult(
    string Status,
    string? GmailAddress,
    IReadOnlyList<string> GrantedScopes);
