using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpiMonitor.Api.Auth;
using UpiMonitor.Api.Authentication;
using UpiMonitor.Api.Contracts;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Notifications;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = FirebaseAuthenticationDefaults.Scheme)]
[Route("api/v1/notification-preferences")]
public sealed class NotificationPreferencesController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly INotificationPreferenceService _preferences;

    public NotificationPreferencesController(
        ICurrentUserService currentUserService,
        INotificationPreferenceService preferences)
    {
        _currentUserService = currentUserService;
        _preferences = preferences;
    }

    [HttpGet]
    public async Task<ActionResult<NotificationPreferenceResponse>> Get(CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        var preferences = await _preferences.GetAsync(user.UserId, cancellationToken).ConfigureAwait(false);
        return Ok(ToResponse(preferences));
    }

    [HttpPut]
    public async Task<ActionResult<NotificationPreferenceResponse>> Update(
        [FromBody] NotificationPreferenceUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        var updated = await _preferences
            .UpdateAsync(
                user.UserId,
                new NotificationPreferences(request.NotifyCredits, request.NotifyDebits, request.NotifyStatusUpdates),
                cancellationToken)
            .ConfigureAwait(false);
        return Ok(ToResponse(updated));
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

    private static NotificationPreferenceResponse ToResponse(NotificationPreferences preferences)
    {
        return new NotificationPreferenceResponse(
            preferences.NotifyCredits,
            preferences.NotifyDebits,
            preferences.NotifyStatusUpdates);
    }
}
