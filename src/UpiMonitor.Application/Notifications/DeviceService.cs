using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Notifications;

public sealed class DeviceService : IDeviceService
{
    private readonly IDeviceRepository _devices;
    private readonly IClock _clock;

    public DeviceService(IDeviceRepository devices, IClock clock)
    {
        _devices = devices;
        _clock = clock;
    }

    public async Task<DeviceRegistrationResult> RegisterAsync(
        Guid userId,
        DevicePlatform platform,
        string fcmToken,
        string? appVersion,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var token = fcmToken.Trim();
        var tokenHash = DeviceTokenHasher.Hash(token);
        var existing = await _devices.FindByTokenHashAsync(tokenHash, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            var created = new Device
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Platform = platform,
                FcmToken = token,
                TokenHash = tokenHash,
                AppVersion = NormalizeAppVersion(appVersion),
                LastSeenAt = now,
                Status = DeviceStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };
            await _devices.SaveAsync(created, isNew: true, cancellationToken).ConfigureAwait(false);
            return ToResult(created);
        }

        existing.UserId = userId;
        existing.Platform = platform;
        existing.FcmToken = token;
        existing.AppVersion = NormalizeAppVersion(appVersion);
        existing.LastSeenAt = now;
        existing.Status = DeviceStatus.Active;
        existing.UpdatedAt = now;
        await _devices.SaveAsync(existing, isNew: false, cancellationToken).ConfigureAwait(false);
        return ToResult(existing);
    }

    public async Task<bool> DeactivateAsync(Guid userId, Guid deviceId, CancellationToken cancellationToken)
    {
        var device = await _devices.FindByIdForUserAsync(userId, deviceId, cancellationToken).ConfigureAwait(false);
        if (device is null)
        {
            return false;
        }

        device.Status = DeviceStatus.Revoked;
        device.UpdatedAt = _clock.UtcNow;
        await _devices.SaveAsync(device, isNew: false, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static DeviceRegistrationResult ToResult(Device device)
    {
        return new DeviceRegistrationResult(
            device.Id,
            device.Platform,
            device.AppVersion,
            device.Status,
            device.LastSeenAt);
    }

    private static string? NormalizeAppVersion(string? appVersion)
    {
        return string.IsNullOrWhiteSpace(appVersion) ? null : appVersion.Trim();
    }
}
