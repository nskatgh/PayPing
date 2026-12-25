using FirebaseAdmin.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;

namespace UpiMonitor.Infrastructure.Firebase;

internal sealed class FirebaseFcmSender : IFcmSender
{
    private readonly FirebaseAppHost _appHost;
    private readonly IOptions<FirebaseOptions> _options;
    private readonly ILogger<FirebaseFcmSender> _logger;

    public FirebaseFcmSender(
        FirebaseAppHost appHost,
        IOptions<FirebaseOptions> options,
        ILogger<FirebaseFcmSender> logger)
    {
        _appHost = appHost;
        _options = options;
        _logger = logger;
    }

    [Obsolete]
    public async Task<FcmSendResult> SendAsync(FcmNotification notification, CancellationToken cancellationToken)
    {
        var projectId = _options.Value.ProjectId;
        if (string.IsNullOrWhiteSpace(projectId))
        {
            _logger.LogError("Firebase:ProjectId is not configured. FCM send cannot run.");
            return new FcmSendResult(false, false, "firebase_unconfigured");
        }

        try
        {
            var message = new Message
            {
                Token = notification.Token,
                Notification = new Notification
                {
                    Title = notification.Title,
                    Body = notification.Body
                },
                Data = notification.Data.ToDictionary(pair => pair.Key, pair => pair.Value),
                Android = new AndroidConfig
                {
                    Priority = Priority.High
                },
                Apns = new ApnsConfig
                {
                    Aps = new Aps
                    {
                        Sound = "default"
                    }
                }
            };

            await _appHost.GetMessaging(projectId)
                .SendAsync(message, cancellationToken)
                .ConfigureAwait(false);
            return new FcmSendResult(true, false, null);
        }
        catch (FirebaseMessagingException exception)
        {
            var tokenInvalid = exception.MessagingErrorCode is MessagingErrorCode.Unregistered
                || (exception.MessagingErrorCode is MessagingErrorCode.InvalidArgument
                    && exception.Message.Contains("registration token", StringComparison.OrdinalIgnoreCase));
            var errorCode = exception.MessagingErrorCode?.ToString().ToLowerInvariant() ?? "fcm_error";
            _logger.LogInformation("FCM send failed with {ErrorCode}.", errorCode);
            return new FcmSendResult(false, tokenInvalid, errorCode);
        }
        catch (InvalidOperationException)
        {
            _logger.LogError("FCM send failed because Firebase is not configured.");
            return new FcmSendResult(false, false, "firebase_unconfigured");
        }
    }
}
