namespace UpiMonitor.Api.Contracts;

public sealed record CurrentUserResponse(
    Guid Id,
    string? Email,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
