using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.PubSub;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("webhooks/google/pubsub")]
public sealed class GooglePubSubWebhookController : ControllerBase
{
    private readonly IPubSubPushTokenVerifier _tokenVerifier;
    private readonly IGmailPushService _gmailPushService;
    private readonly PubSubOptions _options;
    private readonly ILogger<GooglePubSubWebhookController> _logger;

    public GooglePubSubWebhookController(
        IPubSubPushTokenVerifier tokenVerifier,
        IGmailPushService gmailPushService,
        IOptions<PubSubOptions> options,
        ILogger<GooglePubSubWebhookController> logger)
    {
        _tokenVerifier = tokenVerifier;
        _gmailPushService = gmailPushService;
        _options = options.Value;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> Post(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Audience)
            || string.IsNullOrWhiteSpace(_options.PushServiceAccountEmail))
        {
            return Problem(
                title: "Pub/Sub webhook unavailable",
                detail: "Pub/Sub push authentication is not configured.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var authorization = Request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Unauthorized();
        }

        var token = authorization["Bearer ".Length..].Trim();
        var verified = await _tokenVerifier.VerifyAsync(token, cancellationToken).ConfigureAwait(false);
        if (!verified)
        {
            return Unauthorized();
        }

        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        var result = await _gmailPushService.AcceptAsync(body, cancellationToken).ConfigureAwait(false);
        if (result == GmailPushAcceptResult.Invalid)
        {
            _logger.LogWarning("Rejected a Pub/Sub push with an invalid payload.");
            return BadRequest();
        }

        return NoContent();
    }
}
