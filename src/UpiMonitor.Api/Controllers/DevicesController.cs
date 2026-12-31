using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpiMonitor.Api.Auth;
using UpiMonitor.Api.Authentication;
using UpiMonitor.Api.Contracts;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Notifications;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = FirebaseAuthenticationDefaults.Scheme)]
[Route("api/v1/devices")]
public sealed class DevicesController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IDeviceService _devices;

    public DevicesController(ICurrentUserService currentUserService, IDeviceService devices)
    {
        _currentUserService = currentUserService;
        _devices = devices;
    }

    [HttpPost]
    public async Task<ActionResult<DeviceResponse>> Register(
        [FromBody] DeviceRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        if (!TryParsePlatform(request.Platform, out var platform))
        {
            return Problem(
                title: "Invalid platform",
                detail: "Platform must be android, ios, or web.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(request.FcmToken) || request.FcmToken.Trim().Length > 4096)
        {
            return Problem(
                title: "Invalid FCM token",
                detail: "A device FCM token is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var registered = await _devices
            .RegisterAsync(user.UserId, platform, request.FcmToken, request.AppVersion, cancellationToken)
            .ConfigureAwait(false);
        return Ok(new DeviceResponse(
            registered.Id,
            ToPlatformText(registered.Platform),
            registered.AppVersion,
            ToStatusText(registered.Status),
            registered.LastSeenAt));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        var deactivated = await _devices.DeactivateAsync(user.UserId, id, cancellationToken).ConfigureAwait(false);
        if (!deactivated)
        {
            return Problem(
                title: "Device not found",
                detail: "The device was not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return NoContent();
    }

    private async Task<(Guid UserId, ActionResult? Result)> ResolveUserAsync(CancellationToken cancellationToken)
    {
        var resolved = await AuthenticatedUser
            .ResolveAsync(User, _currentUserService, cancellationToken)
            .ConfigureAwait(false);
        if (resolved is null)
        {
            return (Guid.Empty, Unauthorized());
        }

        if (resolved.Access == CurrentUserAccess.AccountUnavailable || resolved.User is null)
        {
            return (Guid.Empty, Problem(
                title: "Account unavailable",
                detail: "This account is not available.",
                statusCode: StatusCodes.Status403Forbidden));
        }

        return (resolved.User.Id, null);
    }

    private static bool TryParsePlatform(string? value, out DevicePlatform platform)
    {
        platform = DevicePlatform.Android;
        if (string.Equals(value, "android", StringComparison.OrdinalIgnoreCase))
        {
            platform = DevicePlatform.Android;
            return true;
        }

        if (string.Equals(value, "ios", StringComparison.OrdinalIgnoreCase))
        {
            platform = DevicePlatform.Ios;
            return true;
        }

        if (string.Equals(value, "web", StringComparison.OrdinalIgnoreCase))
        {
            platform = DevicePlatform.Web;
            return true;
        }

        return false;
    }

    private static string ToPlatformText(DevicePlatform platform)
    {
        return platform switch
        {
            DevicePlatform.Ios => "ios",
            DevicePlatform.Web => "web",
            _ => "android"
        };
    }

    private static string ToStatusText(DeviceStatus status)
    {
        return status switch
        {
            DeviceStatus.Active => "active",
            DeviceStatus.Invalid => "invalid",
            DeviceStatus.Revoked => "revoked",
            _ => "unknown"
        };
    }
}
