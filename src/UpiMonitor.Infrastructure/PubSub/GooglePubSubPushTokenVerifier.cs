using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;

namespace UpiMonitor.Infrastructure.PubSub;

internal sealed class GooglePubSubPushTokenVerifier : IPubSubPushTokenVerifier
{
    private readonly PubSubOptions _options;
    private readonly ILogger<GooglePubSubPushTokenVerifier> _logger;

    public GooglePubSubPushTokenVerifier(
        IOptions<PubSubOptions> options,
        ILogger<GooglePubSubPushTokenVerifier> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<bool> VerifyAsync(string bearerToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(bearerToken)
            || string.IsNullOrWhiteSpace(_options.Audience)
            || string.IsNullOrWhiteSpace(_options.PushServiceAccountEmail))
        {
            return false;
        }

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(
                    bearerToken,
                    new GoogleJsonWebSignature.ValidationSettings
                    {
                        Audience = [_options.Audience]
                    })
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            return payload.EmailVerified
                && string.Equals(
                    payload.Email,
                    _options.PushServiceAccountEmail,
                    StringComparison.OrdinalIgnoreCase);
        }
        catch (InvalidJwtException exception)
        {
            _logger.LogWarning(exception, "Pub/Sub push token validation failed.");
            return false;
        }
    }
}
