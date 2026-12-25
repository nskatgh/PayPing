using FirebaseAdmin.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Common.Options;

namespace UpiMonitor.Infrastructure.Firebase;

internal sealed class FirebaseAdminIdTokenVerifier : IFirebaseIdTokenVerifier
{
    private readonly FirebaseAppHost _appHost;
    private readonly IOptions<FirebaseOptions> _options;
    private readonly ILogger<FirebaseAdminIdTokenVerifier> _logger;

    public FirebaseAdminIdTokenVerifier(
        FirebaseAppHost appHost,
        IOptions<FirebaseOptions> options,
        ILogger<FirebaseAdminIdTokenVerifier> logger)
    {
        _appHost = appHost;
        _options = options;
        _logger = logger;
    }

    public async Task<FirebaseIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        var projectId = _options.Value.ProjectId;
        if (string.IsNullOrWhiteSpace(projectId))
        {
            _logger.LogError("Firebase:ProjectId is not configured. ID token verification cannot run.");
            return null;
        }

        try
        {
            var decoded = await _appHost.GetAuth(projectId)
                .VerifyIdTokenAsync(idToken, cancellationToken)
                .ConfigureAwait(false);

            return new FirebaseIdentity(decoded.Uid, ReadEmail(decoded));
        }
        catch (FirebaseAuthException exception)
        {
            _logger.LogInformation(exception, "Firebase ID token verification failed.");
            return null;
        }
        catch (ArgumentNullException exception)
        {
            _logger.LogError(exception, "Firebase Admin SDK is not configured for ID token verification.");
            return null;
        }
        catch (ArgumentException exception)
        {
            _logger.LogInformation(exception, "Firebase ID token verification rejected a malformed token.");
            return null;
        }
    }

    private static string? ReadEmail(FirebaseToken token)
    {
        if (token.Claims.TryGetValue("email", out var emailValue) && emailValue is string email)
        {
            return email;
        }

        return null;
    }
}
