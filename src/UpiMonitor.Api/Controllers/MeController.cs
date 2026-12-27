using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpiMonitor.Api.Authentication;
using UpiMonitor.Api.Contracts;
using UpiMonitor.Application.Auth;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = FirebaseAuthenticationDefaults.Scheme)]
[Route("api/v1/me")]
public sealed class MeController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IAccountDeletionService _accountDeletionService;

    public MeController(
        ICurrentUserService currentUserService,
        IAccountDeletionService accountDeletionService)
    {
        _currentUserService = currentUserService;
        _accountDeletionService = accountDeletionService;
    }

    [HttpGet]
    public async Task<ActionResult<CurrentUserResponse>> Get(CancellationToken cancellationToken)
    {
        var firebaseUid = User.FindFirstValue(FirebaseAuthenticationDefaults.FirebaseUidClaim)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(firebaseUid))
        {
            return Unauthorized();
        }

        var email = User.FindFirstValue(ClaimTypes.Email);
        var result = await _currentUserService
            .GetOrCreateAsync(firebaseUid, email, cancellationToken)
            .ConfigureAwait(false);

        if (result.Access == CurrentUserAccess.AccountUnavailable || result.User is null)
        {
            return Problem(
                title: "Account unavailable",
                detail: "This account is not available.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        return Ok(ToResponse(result.User));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        var firebaseUid = User.FindFirstValue(FirebaseAuthenticationDefaults.FirebaseUidClaim)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(firebaseUid))
        {
            return Unauthorized();
        }

        var email = User.FindFirstValue(ClaimTypes.Email);
        var result = await _accountDeletionService
            .RequestAsync(firebaseUid, email, cancellationToken)
            .ConfigureAwait(false);

        return result switch
        {
            AccountDeletionRequestResult.Accepted => Accepted(new AccountDeletionResponse("deletion_pending")),
            AccountDeletionRequestResult.NotFound => Problem(
                title: "Account not found",
                detail: "The account was not found.",
                statusCode: StatusCodes.Status404NotFound),
            _ => Problem(
                title: "Account unavailable",
                detail: "This account is not available.",
                statusCode: StatusCodes.Status403Forbidden)
        };
    }

    private static CurrentUserResponse ToResponse(CurrentUser user)
    {
        return new CurrentUserResponse(
            user.Id,
            user.Email,
            ToStatusText(user.Status),
            user.CreatedAt,
            user.UpdatedAt);
    }

    private static string ToStatusText(UserStatus status)
    {
        return status switch
        {
            UserStatus.Active => "active",
            UserStatus.DeletionPending => "deletion_pending",
            UserStatus.Deleted => "deleted",
            _ => "unknown"
        };
    }
}
