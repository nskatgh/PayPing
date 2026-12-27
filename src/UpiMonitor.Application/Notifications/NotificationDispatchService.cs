using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Notifications;

public sealed class NotificationDispatchService : INotificationDispatchService
{
    private readonly INotificationOutboxRepository _outbox;
    private readonly IFcmSender _fcmSender;
    private readonly IUserRepository _users;
    private readonly INotificationPreferenceService _preferences;
    private readonly IClock _clock;
    private readonly NotificationOptions _options;

    public NotificationDispatchService(
        INotificationOutboxRepository outbox,
        IFcmSender fcmSender,
        IUserRepository users,
        INotificationPreferenceService preferences,
        IClock clock,
        IOptions<NotificationOptions> options)
    {
        _outbox = outbox;
        _fcmSender = fcmSender;
        _users = users;
        _preferences = preferences;
        _clock = clock;
        _options = options.Value;
    }

    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken)
    {
        var processed = 0;
        var leaseSeconds = _options.LeaseSeconds <= 0 ? 60 : _options.LeaseSeconds;
        while (!cancellationToken.IsCancellationRequested)
        {
            var item = await _outbox
                .TryClaimNextAsync(_clock.UtcNow.AddSeconds(leaseSeconds), cancellationToken)
                .ConfigureAwait(false);
            if (item is null)
            {
                break;
            }

            await DispatchOneAsync(item, cancellationToken).ConfigureAwait(false);
            processed++;
        }

        return processed;
    }

    private async Task DispatchOneAsync(NotificationOutboxItem item, CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdAsync(item.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null || user.Status != UserStatus.Active)
        {
            await _outbox.MarkCancelledAsync(item.Id, "account_unavailable", cancellationToken).ConfigureAwait(false);
            return;
        }

        var preferences = await _preferences.GetAsync(item.UserId, cancellationToken).ConfigureAwait(false);
        if (!preferences.Allows(item.NotificationType))
        {
            await _outbox.MarkCancelledAsync(item.Id, "preference_disabled", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (item.DeviceId is null)
        {
            await _outbox.MarkSentAsync(item.Id, "no_active_devices", cancellationToken).ConfigureAwait(false);
            return;
        }

        var device = await _outbox.FindDeviceAsync(item.DeviceId.Value, cancellationToken).ConfigureAwait(false);
        if (device is null || device.Status != DeviceStatus.Active || device.UserId != item.UserId)
        {
            await _outbox.MarkSentAsync(item.Id, "device_inactive", cancellationToken).ConfigureAwait(false);
            return;
        }

        decimal? amount = null;
        if (item.TransactionId is not null)
        {
            var transaction = await _outbox
                .FindTransactionAsync(item.TransactionId.Value, cancellationToken)
                .ConfigureAwait(false);
            amount = transaction?.Amount;
        }

        if (amount is null && item.TransactionEventId is not null)
        {
            var transactionEvent = await _outbox
                .FindEventAsync(item.TransactionEventId.Value, cancellationToken)
                .ConfigureAwait(false);
            amount = transactionEvent?.Amount;
        }

        var notification = new FcmNotification(
            device.FcmToken,
            NotificationCopy.Title,
            NotificationCopy.BodyFor(item.NotificationType, amount),
            new Dictionary<string, string>
            {
                ["transactionId"] = item.TransactionId?.ToString("D") ?? string.Empty,
                ["notificationType"] = item.NotificationType,
                ["payloadVersion"] = item.PayloadVersion
            });

        var result = await _fcmSender.SendAsync(notification, cancellationToken).ConfigureAwait(false);
        if (result.Succeeded)
        {
            await _outbox.MarkSentAsync(item.Id, null, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (result.TokenInvalid)
        {
            await _outbox.MarkDeviceInvalidAsync(device.Id, cancellationToken).ConfigureAwait(false);
            await _outbox.MarkSentAsync(item.Id, result.ErrorCode ?? "token_invalid", cancellationToken).ConfigureAwait(false);
            return;
        }

        var maxAttempts = _options.MaxAttempts <= 0 ? 8 : _options.MaxAttempts;
        var errorCode = result.ErrorCode ?? "fcm_send_failed";
        if (item.AttemptCount >= maxAttempts)
        {
            await _outbox.MarkDeadLetterAsync(item.Id, errorCode, cancellationToken).ConfigureAwait(false);
            return;
        }

        var retryDelay = _options.RetryDelaySeconds <= 0 ? 30 : _options.RetryDelaySeconds;
        var backoffSeconds = Math.Min(retryDelay * (int)Math.Pow(2, Math.Max(item.AttemptCount - 1, 0)), 15 * 60);
        await _outbox
            .MarkRetryAsync(item.Id, _clock.UtcNow.AddSeconds(backoffSeconds), errorCode, cancellationToken)
            .ConfigureAwait(false);
    }
}
