using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpiMonitor.Api.Auth;
using UpiMonitor.Api.Authentication;
using UpiMonitor.Api.Contracts;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Transactions;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = FirebaseAuthenticationDefaults.Scheme)]
[Route("api/v1/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly ITransactionQueryService _transactions;

    public DashboardController(
        ICurrentUserService currentUserService,
        ITransactionQueryService transactions)
    {
        _currentUserService = currentUserService;
        _transactions = transactions;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryResponse>> GetSummary(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var resolved = await AuthenticatedUser
            .ResolveAsync(User, _currentUserService, cancellationToken)
            .ConfigureAwait(false);
        if (resolved is null)
        {
            return Unauthorized();
        }

        if (resolved.Access == CurrentUserAccess.AccountUnavailable || resolved.User is null)
        {
            return Problem(
                title: "Account unavailable",
                detail: "This account is not available.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var outcome = await _transactions
            .GetDashboardSummaryAsync(resolved.User.Id, from, to, cancellationToken)
            .ConfigureAwait(false);
        if (outcome.Error is not null)
        {
            return Problem(
                title: outcome.Error.Title,
                detail: outcome.Error.Detail,
                statusCode: StatusCodes.Status400BadRequest);
        }

        var summary = outcome.Value!;
        return Ok(new DashboardSummaryResponse(
            summary.From,
            summary.To,
            summary.Currency,
            summary.DetectedCreditTotal,
            summary.DetectedDebitTotal,
            summary.DetectedCreditCount,
            summary.DetectedDebitCount,
            summary.Description));
    }
}
