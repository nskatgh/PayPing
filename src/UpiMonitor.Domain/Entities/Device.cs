using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class Device
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public DevicePlatform Platform { get; set; }

    public string FcmToken { get; set; } = string.Empty;

    public string TokenHash { get; set; } = string.Empty;

    public string? AppVersion { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public DeviceStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
