using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Auth;

public sealed record CurrentUser(
    Guid Id,
    string? Email,
    UserStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
