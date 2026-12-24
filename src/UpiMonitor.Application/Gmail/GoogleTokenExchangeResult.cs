namespace UpiMonitor.Application.Gmail;

public sealed record GoogleTokenExchangeResult(
    string AccessToken,
    string? RefreshToken,
    string Scope,
    string TokenType);
