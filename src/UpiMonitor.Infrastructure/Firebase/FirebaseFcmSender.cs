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
    private readonly IOptions<PublicUrlOptions> _publicUrls;
    private readonly ILogger<FirebaseFcmSender> _logger;

    public FirebaseFcmSender(
        FirebaseAppHost appHost,
        IOptions<FirebaseOptions> options,
        IOptions<PublicUrlOptions> publicUrls,
        ILogger<FirebaseFcmSender> logger)
    {
        _appHost = appHost;
        _options = options;
        _publicUrls = publicUrls;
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
                },
                Webpush = BuildWebpushConfig(notification)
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

    private WebpushConfig? BuildWebpushConfig(FcmNotification notification)
    {
        var clickUrl = BuildClickUrl(notification);
        if (string.IsNullOrWhiteSpace(clickUrl))
        {
            return new WebpushConfig
            {
                Notification = new WebpushNotification
                {
                    Title = notification.Title,
                    Body = notification.Body,
                    Icon = "/payping-logo.png"
                }
            };
        }

        return new WebpushConfig
        {
            FcmOptions = new WebpushFcmOptions
            {
                Link = clickUrl
            },
            Notification = new WebpushNotification
            {
                Title = notification.Title,
                Body = notification.Body,
                Icon = "/payping-logo.png"
            }
        };
    }

    private string? BuildClickUrl(FcmNotification notification)
    {
        var pwaBaseUrl = _publicUrls.Value.PwaBaseUrl;
        if (string.IsNullOrWhiteSpace(pwaBaseUrl)
            || !Uri.TryCreate(pwaBaseUrl, UriKind.Absolute, out var pwaUri))
        {
            return null;
        }

        var origin = pwaUri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        if (notification.Data.TryGetValue("transactionId", out var transactionId)
            && Guid.TryParse(transactionId, out _))
        {
            return origin + "/transactions/" + transactionId;
        }

        return origin + "/";
    }
}
