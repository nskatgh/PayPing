using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("oauth/google/callback")]
public sealed class GoogleOAuthCallbackController : ControllerBase
{
    private readonly IGmailOAuthService _gmailOAuthService;
    private readonly PublicUrlOptions _publicUrls;

    public GoogleOAuthCallbackController(
        IGmailOAuthService gmailOAuthService,
        IOptions<PublicUrlOptions> publicUrls)
    {
        _gmailOAuthService = gmailOAuthService;
        _publicUrls = publicUrls.Value;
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

        if (GmailOAuthService.IsWebClientState(state)
            && TryBuildPwaRedirect(result, out var redirectUrl))
        {
            return Redirect(redirectUrl);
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

    private bool TryBuildPwaRedirect(GmailOAuthCallbackResult result, out string redirectUrl)
    {
        redirectUrl = string.Empty;
        if (string.IsNullOrWhiteSpace(_publicUrls.PwaBaseUrl)
            || !Uri.TryCreate(_publicUrls.PwaBaseUrl, UriKind.Absolute, out var pwaUri)
            || (pwaUri.Scheme != Uri.UriSchemeHttps && pwaUri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        var origin = pwaUri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        if (result.Succeeded)
        {
            redirectUrl = origin + "/gmail/connected";
            return true;
        }

        redirectUrl = origin + "/gmail/connect-error?reason=" + Uri.EscapeDataString(result.Message);
        return true;
    }
}
