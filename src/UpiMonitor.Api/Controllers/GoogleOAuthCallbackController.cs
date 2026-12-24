using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("oauth/google/callback")]
public sealed class GoogleOAuthCallbackController : ControllerBase
{
    private readonly IGmailOAuthService _gmailOAuthService;

    public GoogleOAuthCallbackController(IGmailOAuthService gmailOAuthService)
    {
        _gmailOAuthService = gmailOAuthService;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        CancellationToken cancellationToken)
    {
        GmailOAuthCallbackResult result;
        try
        {
            result = await _gmailOAuthService
                .CompleteCallbackAsync(code, state, error, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            result = GmailOAuthCallbackResult.Failure("Gmail connection is not configured.");
        }

        var status = result.Succeeded ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest;
        var html = "<!DOCTYPE html><html><body><p>"
            + System.Net.WebUtility.HtmlEncode(result.Message)
            + "</p></body></html>";
        return new ContentResult
        {
            StatusCode = status,
            ContentType = "text/html; charset=utf-8",
            Content = html
        };
    }
}
