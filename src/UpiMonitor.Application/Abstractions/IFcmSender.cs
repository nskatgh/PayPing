namespace UpiMonitor.Application.Abstractions;

public interface IFcmSender
{
    Task<FcmSendResult> SendAsync(FcmNotification notification, CancellationToken cancellationToken);
}

public sealed record FcmNotification(
    string Token,
    string Title,
    string Body,
    IReadOnlyDictionary<string, string> Data);

public sealed record FcmSendResult(bool Succeeded, bool TokenInvalid, string? ErrorCode);
