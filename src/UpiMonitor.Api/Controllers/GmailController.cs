using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpiMonitor.Api.Auth;
using UpiMonitor.Api.Authentication;
using UpiMonitor.Api.Contracts;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = FirebaseAuthenticationDefaults.Scheme)]
[Route("api/v1/gmail")]
public sealed class GmailController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IGmailOAuthService _gmailOAuthService;
    private readonly IGmailConnectionService _gmailConnectionService;

    public GmailController(
        ICurrentUserService currentUserService,
        IGmailOAuthService gmailOAuthService,
        IGmailConnectionService gmailConnectionService)
    {
        _currentUserService = currentUserService;
        _gmailOAuthService = gmailOAuthService;
        _gmailConnectionService = gmailConnectionService;
    }

    [HttpPost("connect-sessions")]
    public async Task<ActionResult<GmailConnectSessionResponse>> CreateConnectSession(
        [FromQuery] string? client,
        CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        try
        {
            var session = await _gmailOAuthService
                .CreateConnectSessionAsync(user.UserId, cancellationToken, client)
                .ConfigureAwait(false);
            return Ok(new GmailConnectSessionResponse(session.AuthorizationUrl, session.ExpiresAt));
        }
        catch (InvalidOperationException)
        {
            return Problem(
                title: "Gmail connection unavailable",
                detail: "Gmail connection is not configured.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpGet("connection")]
    public async Task<ActionResult<GmailConnectionResponse>> GetConnection(CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        var connection = await _gmailOAuthService
            .GetConnectionAsync(user.UserId, cancellationToken)
            .ConfigureAwait(false);
        return Ok(new GmailConnectionResponse(connection.Status, connection.GmailAddress, connection.GrantedScopes));
    }

    [HttpDelete("connection")]
    public async Task<IActionResult> Disconnect(CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        await _gmailConnectionService.DisconnectAsync(user.UserId, cancellationToken).ConfigureAwait(false);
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
}
