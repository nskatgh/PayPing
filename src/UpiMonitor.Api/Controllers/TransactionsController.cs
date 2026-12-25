using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpiMonitor.Api.Auth;
using UpiMonitor.Api.Authentication;
using UpiMonitor.Api.Contracts;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Transactions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Api.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = FirebaseAuthenticationDefaults.Scheme)]
[Route("api/v1/transactions")]
public sealed class TransactionsController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly ITransactionQueryService _transactions;

    public TransactionsController(
        ICurrentUserService currentUserService,
        ITransactionQueryService transactions)
    {
        _currentUserService = currentUserService;
        _transactions = transactions;
    }

    [HttpGet]
    public async Task<ActionResult<TransactionListResponse>> List(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] string? direction,
        [FromQuery] string? status,
        [FromQuery] string? bank,
        [FromQuery] string? q,
        [FromQuery] string? cursor,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        if (!TryParseDirection(direction, out var parsedDirection))
        {
            return Problem(
                title: "Invalid direction",
                detail: "Direction must be credit, debit, or unknown.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!TryParseStatus(status, out var parsedStatus))
        {
            return Problem(
                title: "Invalid status",
                detail: "Status must be success, failed, pending, reversed, refunded, or unknown.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var outcome = await _transactions
            .ListAsync(
                user.UserId,
                new TransactionListQuery(from, to, parsedDirection, parsedStatus, bank, q, cursor, limit ?? 20),
                cancellationToken)
            .ConfigureAwait(false);
        if (outcome.Error is not null)
        {
            return Problem(
                title: outcome.Error.Title,
                detail: outcome.Error.Detail,
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = outcome.Value!;
        return Ok(new TransactionListResponse(
            result.Items.Select(ToListItem).ToList(),
            result.NextCursor));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TransactionDetailResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(cancellationToken).ConfigureAwait(false);
        if (user.Result is not null)
        {
            return user.Result;
        }

        var detail = await _transactions.GetAsync(user.UserId, id, cancellationToken).ConfigureAwait(false);
        if (detail is null)
        {
            return Problem(
                title: "Transaction not found",
                detail: "The transaction was not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        Response.Headers.ETag = $"\"{detail.LastUpdatedAt.UtcTicks}\"";
        return Ok(ToDetail(detail));
    }

    private async Task<(Guid UserId, ActionResult? Result)> ResolveUserAsync(CancellationToken cancellationToken)
    {
        var resolved = await AuthenticatedUser
            .ResolveAsync(User, _currentUserService, cancellationToken)
            .ConfigureAwait(false);
        if (resolved is null)
        {
            return (Guid.Empty, Unauthorized());
        }

        if (resolved.Access == CurrentUserAccess.AccountUnavailable || resolved.User is null)
        {
            return (Guid.Empty, Problem(
                title: "Account unavailable",
                detail: "This account is not available.",
                statusCode: StatusCodes.Status403Forbidden));
        }

        return (resolved.User.Id, null);
    }

    private static TransactionListItemResponse ToListItem(TransactionListItem item)
    {
        return new TransactionListItemResponse(
            item.Id,
            ToDirectionText(item.Direction),
            item.Amount,
            item.Currency,
            ToStatusText(item.Status),
            item.CounterpartyName,
            item.CounterpartyUpiId,
            item.MaskedAccountIdentifier,
            item.BankName,
            item.UtrReference,
            item.TransactionAt,
            item.FirstDetectedAt,
            item.LastUpdatedAt,
            item.Confidence,
            item.Provenance);
    }

    private static TransactionDetailResponse ToDetail(TransactionDetail detail)
    {
        return new TransactionDetailResponse(
            detail.Id,
            ToDirectionText(detail.Direction),
            detail.Amount,
            detail.Currency,
            ToStatusText(detail.Status),
            detail.CounterpartyName,
            detail.CounterpartyUpiId,
            detail.MaskedAccountIdentifier,
            detail.BankName,
            detail.UtrReference,
            detail.TransactionAt,
            detail.FirstDetectedAt,
            detail.LastUpdatedAt,
            detail.Confidence,
            detail.Provenance,
            detail.Events.Select(entity => new TransactionEventResponse(
                entity.Id,
                ToEventTypeText(entity.EventType),
                ToStatusText(entity.EventStatus),
                entity.Amount,
                entity.EventAt,
                entity.ParserName,
                entity.ParserVersion,
                entity.Confidence,
                entity.SourceGmailMessageId,
                entity.SourceReceivedAt,
                entity.CreatedAt)).ToList());
    }

    private static bool TryParseDirection(string? value, out TransactionDirection? direction)
    {
        direction = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        direction = value.Trim().ToLowerInvariant() switch
        {
            "credit" => TransactionDirection.Credit,
            "debit" => TransactionDirection.Debit,
            "unknown" => TransactionDirection.Unknown,
            _ => null
        };
        return direction is not null;
    }

    private static bool TryParseStatus(string? value, out TransactionStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        status = value.Trim().ToLowerInvariant() switch
        {
            "success" => TransactionStatus.Success,
            "failed" => TransactionStatus.Failed,
            "pending" => TransactionStatus.Pending,
            "reversed" => TransactionStatus.Reversed,
            "refunded" => TransactionStatus.Refunded,
            "unknown" => TransactionStatus.Unknown,
            _ => null
        };
        return status is not null;
    }

    internal static string ToDirectionText(TransactionDirection direction)
    {
        return direction switch
        {
            TransactionDirection.Credit => "credit",
            TransactionDirection.Debit => "debit",
            TransactionDirection.Unknown => "unknown",
            _ => "unknown"
        };
    }

    internal static string ToStatusText(TransactionStatus status)
    {
        return status switch
        {
            TransactionStatus.Success => "success",
            TransactionStatus.Failed => "failed",
            TransactionStatus.Pending => "pending",
            TransactionStatus.Reversed => "reversed",
            TransactionStatus.Refunded => "refunded",
            TransactionStatus.Unknown => "unknown",
            _ => "unknown"
        };
    }

    internal static string ToEventTypeText(TransactionEventType eventType)
    {
        return eventType switch
        {
            TransactionEventType.Credit => "credit",
            TransactionEventType.Debit => "debit",
            TransactionEventType.Failed => "failed",
            TransactionEventType.Pending => "pending",
            TransactionEventType.Refund => "refund",
            TransactionEventType.Reversal => "reversal",
            TransactionEventType.StatusUpdate => "status_update",
            TransactionEventType.Unknown => "unknown",
            _ => "unknown"
        };
    }
}
