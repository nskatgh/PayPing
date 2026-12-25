using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Parsers;

namespace UpiMonitor.Application.Transactions;

public sealed class TransactionPersistenceService : ITransactionPersistenceService
{
    private readonly ITransactionRepository _transactions;
    private readonly IEnvelopeEncryptor _encryptor;
    private readonly IClock _clock;

    public TransactionPersistenceService(
        ITransactionRepository transactions,
        IEnvelopeEncryptor encryptor,
        IClock clock)
    {
        _transactions = transactions;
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

        await _transactions.SaveAsync(transaction, transactionEvent, isNew, cancellationToken).ConfigureAwait(false);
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

        if (parsedEvent.EventType is not (TransactionEventType.Refund or TransactionEventType.Reversal)
            || parsedEvent.Amount is null)
        {
            return null;
        }

        var candidates = await _transactions
            .FindRefundCandidatesAsync(
                userId,
                parsedEvent.BankName,
                parsedEvent.Amount.Value,
                parsedEvent.MaskedAccountIdentifier,
                parsedEvent.CounterpartyName,
                parsedEvent.TransactionAt,
                cancellationToken)
            .ConfigureAwait(false);
        return candidates.Count == 1 ? candidates[0] : null;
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
