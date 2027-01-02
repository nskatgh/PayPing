using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Notifications;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Parsers;

namespace UpiMonitor.Application.Transactions;

public sealed class TransactionPersistenceService : ITransactionPersistenceService
{
    private readonly ITransactionRepository _transactions;
    private readonly IDeviceRepository _devices;
    private readonly INotificationPreferenceService _preferences;
    private readonly IUserRepository _users;
    private readonly IEnvelopeEncryptor _encryptor;
    private readonly IClock _clock;

    public TransactionPersistenceService(
        ITransactionRepository transactions,
        IDeviceRepository devices,
        INotificationPreferenceService preferences,
        IUserRepository users,
        IEnvelopeEncryptor encryptor,
        IClock clock)
    {
        _transactions = transactions;
        _devices = devices;
        _preferences = preferences;
        _users = users;
        _encryptor = encryptor;
        _clock = clock;
    }

    public async Task PersistAsync(
        GmailAccount account,
        IngestedMessage message,
        ParseResult parseResult,
        CancellationToken cancellationToken)
    {
        if (parseResult.RequiresReview
            || parseResult.Unsupported
            || parseResult.Classification != MessageClassification.Transaction
            || parseResult.Confidence == ParseConfidence.Low)
        {
            return;
        }

        foreach (var parsedEvent in parseResult.Events)
        {
            await PersistEventAsync(account, message, parseResult, parsedEvent, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task PersistEventAsync(
        GmailAccount account,
        IngestedMessage message,
        ParseResult parseResult,
        ParsedTransactionEvent parsedEvent,
        CancellationToken cancellationToken)
    {
        var fingerprint = TransactionFingerprint.Create(
            message.Id,
            parsedEvent.EventType,
            parsedEvent.Amount,
            parsedEvent.UtrReference,
            parsedEvent.TransactionAt);
        if (await _transactions.EventFingerprintExistsAsync(message.Id, fingerprint, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var now = _clock.UtcNow;
        var transaction = await FindMatchAsync(account.UserId, parsedEvent, cancellationToken).ConfigureAwait(false);
        var isNew = transaction is null;
        if (transaction is null)
        {
            transaction = new Transaction
            {
                Id = Guid.NewGuid(),
                UserId = account.UserId,
                Direction = parsedEvent.Direction,
                Amount = parsedEvent.Amount,
                Currency = string.IsNullOrWhiteSpace(parsedEvent.Currency) ? "INR" : parsedEvent.Currency,
                CurrentStatus = parsedEvent.Status,
                CounterpartyName = parsedEvent.CounterpartyName,
                CounterpartyUpiIdEncrypted = EncryptUpi(parsedEvent.CounterpartyUpiId),
                MaskedAccountIdentifier = parsedEvent.MaskedAccountIdentifier,
                BankName = parsedEvent.BankName,
                UtrReference = parsedEvent.UtrReference,
                TransactionAt = parsedEvent.TransactionAt,
                FirstDetectedAt = now,
                LastUpdatedAt = now,
                Confidence = ToScore(parseResult.Confidence),
                CreatedAt = now,
                UpdatedAt = now
            };
        }
        else
        {
            ApplyLaterEvent(transaction, parsedEvent, parseResult.Confidence, now);
        }

        var transactionEvent = new TransactionEvent
        {
            Id = Guid.NewGuid(),
            TransactionId = transaction.Id,
            SourceMessageId = message.Id,
            EventType = parsedEvent.EventType,
            EventStatus = parsedEvent.Status,
            Amount = parsedEvent.Amount,
            EventAt = parsedEvent.TransactionAt,
            ParserName = parseResult.ParserName,
            ParserVersion = parseResult.ParserVersion,
            Confidence = ToScore(parseResult.Confidence),
            EventFingerprint = fingerprint,
            CreatedAt = now
        };

        var user = await _users.FindByIdAsync(account.UserId, cancellationToken).ConfigureAwait(false);
        var notificationType = NotificationCopy.TypeFor(parsedEvent.EventType, parsedEvent.Direction);
        IReadOnlyList<NotificationOutboxItem> outboxItems = [];
        var duplicatePaymentCopy = !isNew
            && parsedEvent.EventType is TransactionEventType.Debit or TransactionEventType.Credit;
        if (!duplicatePaymentCopy && user is not null && user.Status == UserStatus.Active)
        {
            var preferences = await _preferences.GetAsync(account.UserId, cancellationToken).ConfigureAwait(false);
            if (preferences.Allows(notificationType))
            {
                var devices = await _devices.ListActiveByUserIdAsync(account.UserId, cancellationToken).ConfigureAwait(false);
                outboxItems = CreateOutboxItems(
                    account.UserId,
                    transaction.Id,
                    transactionEvent.Id,
                    notificationType,
                    devices,
                    now);
            }
        }

        await _transactions
            .SaveAsync(transaction, transactionEvent, isNew, outboxItems, cancellationToken)
            .ConfigureAwait(false);
    }

    private static List<NotificationOutboxItem> CreateOutboxItems(
        Guid userId,
        Guid transactionId,
        Guid transactionEventId,
        string notificationType,
        IReadOnlyList<Device> devices,
        DateTimeOffset now)
    {
        if (devices.Count == 0)
        {
            return
            [
                CreateOutboxItem(userId, null, transactionId, transactionEventId, notificationType, now)
            ];
        }

        return devices
            .Select(device => CreateOutboxItem(
                userId,
                device.Id,
                transactionId,
                transactionEventId,
                notificationType,
                now))
            .ToList();
    }

    private static NotificationOutboxItem CreateOutboxItem(
        Guid userId,
        Guid? deviceId,
        Guid transactionId,
        Guid transactionEventId,
        string notificationType,
        DateTimeOffset now)
    {
        var devicePart = deviceId?.ToString("N") ?? "none";
        return new NotificationOutboxItem
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DeviceId = deviceId,
            TransactionId = transactionId,
            TransactionEventId = transactionEventId,
            NotificationType = notificationType,
            DedupeKey = $"{transactionEventId:N}:{devicePart}:{notificationType}",
            PayloadVersion = NotificationCopy.PayloadVersion,
            Status = OutboxStatus.Pending,
            AttemptCount = 0,
            NextAttemptAt = now,
            CreatedAt = now
        };
    }

    private async Task<Transaction?> FindMatchAsync(
        Guid userId,
        ParsedTransactionEvent parsedEvent,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(parsedEvent.UtrReference) && !string.IsNullOrWhiteSpace(parsedEvent.BankName))
        {
            var byUtr = await _transactions
                .FindByUserBankAndUtrAsync(userId, parsedEvent.BankName, parsedEvent.UtrReference, cancellationToken)
                .ConfigureAwait(false);
            if (byUtr is not null)
            {
                return byUtr;
            }
        }

        if (parsedEvent.EventType is TransactionEventType.Refund or TransactionEventType.Reversal)
        {
            if (parsedEvent.Amount is null)
            {
                return null;
            }

            var refundCandidates = await _transactions
                .FindRefundCandidatesAsync(
                    userId,
                    parsedEvent.BankName,
                    parsedEvent.Amount.Value,
                    parsedEvent.MaskedAccountIdentifier,
                    parsedEvent.CounterpartyName,
                    parsedEvent.TransactionAt,
                    cancellationToken)
                .ConfigureAwait(false);
            return refundCandidates.Count == 1 ? refundCandidates[0] : null;
        }

        if (!string.IsNullOrWhiteSpace(parsedEvent.UtrReference)
            || parsedEvent.EventType is not (TransactionEventType.Debit or TransactionEventType.Credit)
            || parsedEvent.Amount is null
            || parsedEvent.TransactionAt is null
            || string.IsNullOrWhiteSpace(parsedEvent.BankName)
            || string.IsNullOrWhiteSpace(parsedEvent.MaskedAccountIdentifier))
        {
            return null;
        }

        var (dayStart, dayEnd) = IndiaDayBounds(parsedEvent.TransactionAt.Value);
        var fallbackCandidates = await _transactions
            .FindFallbackCandidatesAsync(
                userId,
                parsedEvent.BankName,
                parsedEvent.Amount.Value,
                parsedEvent.Direction,
                parsedEvent.MaskedAccountIdentifier,
                parsedEvent.CounterpartyName,
                dayStart,
                dayEnd,
                cancellationToken)
            .ConfigureAwait(false);
        return fallbackCandidates.Count == 1 ? fallbackCandidates[0] : null;
    }

    private static (DateTimeOffset DayStart, DateTimeOffset DayEnd) IndiaDayBounds(DateTimeOffset transactionAt)
    {
        var indiaOffset = TimeSpan.FromHours(5.5);
        var local = transactionAt.ToOffset(indiaOffset);
        var dayStart = new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, indiaOffset).ToUniversalTime();
        return (dayStart, dayStart.AddDays(1));
    }

    private void ApplyLaterEvent(
        Transaction transaction,
        ParsedTransactionEvent parsedEvent,
        ParseConfidence confidence,
        DateTimeOffset now)
    {
        transaction.CurrentStatus = parsedEvent.Status;
        transaction.LastUpdatedAt = now;
        transaction.UpdatedAt = now;
        transaction.Confidence = ToScore(confidence);
        transaction.CounterpartyName ??= parsedEvent.CounterpartyName;
        transaction.MaskedAccountIdentifier ??= parsedEvent.MaskedAccountIdentifier;
        transaction.BankName ??= parsedEvent.BankName;
        transaction.UtrReference ??= parsedEvent.UtrReference;
        transaction.TransactionAt ??= parsedEvent.TransactionAt;
        transaction.Amount ??= parsedEvent.Amount;
        if (transaction.CounterpartyUpiIdEncrypted is null)
        {
            transaction.CounterpartyUpiIdEncrypted = EncryptUpi(parsedEvent.CounterpartyUpiId);
        }
    }

    private byte[]? EncryptUpi(string? upiId)
    {
        return string.IsNullOrWhiteSpace(upiId) ? null : _encryptor.Encrypt(upiId);
    }

    private static decimal ToScore(ParseConfidence confidence)
    {
        return confidence switch
        {
            ParseConfidence.High => 0.900m,
            ParseConfidence.Medium => 0.600m,
            _ => 0.200m
        };
    }
}
