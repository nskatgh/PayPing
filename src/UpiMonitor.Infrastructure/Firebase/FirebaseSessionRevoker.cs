using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;

namespace UpiMonitor.Infrastructure.Firebase;

internal sealed class FirebaseSessionRevoker : IFirebaseSessionRevoker
{
    private readonly FirebaseAppHost _appHost;
    private readonly FirebaseOptions _options;
    private readonly ILogger<FirebaseSessionRevoker> _logger;

    public FirebaseSessionRevoker(
        FirebaseAppHost appHost,
        IOptions<FirebaseOptions> options,
        ILogger<FirebaseSessionRevoker> logger)
    {
        _appHost = appHost;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RevokeRefreshTokensAsync(string firebaseUid, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ProjectId) || string.IsNullOrWhiteSpace(firebaseUid))
        {
            return;
        }

        try
        {
            var auth = _appHost.GetAuth(_options.ProjectId);
            await auth.RevokeRefreshTokensAsync(firebaseUid, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Firebase session revocation failed.");
        }
    }
}
