using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Notifications;

public interface IDeviceService
{
    Task<DeviceRegistrationResult> RegisterAsync(
        Guid userId,
        DevicePlatform platform,
        string fcmToken,
        string? appVersion,
        CancellationToken cancellationToken);

    Task<bool> DeactivateAsync(Guid userId, Guid deviceId, CancellationToken cancellationToken);
}

public sealed record DeviceRegistrationResult(
    Guid Id,
    DevicePlatform Platform,
    string? AppVersion,
    DeviceStatus Status,
    DateTimeOffset LastSeenAt);
