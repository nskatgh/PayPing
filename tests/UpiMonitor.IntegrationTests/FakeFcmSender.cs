using UpiMonitor.Application.Abstractions;

namespace UpiMonitor.IntegrationTests;

public sealed class FakeFcmSender : IFcmSender
{
    public List<FcmNotification> Sent { get; } = [];

    public HashSet<string> InvalidTokens { get; } = new(StringComparer.Ordinal);

    public bool FailTransiently { get; set; }

    public Task<FcmSendResult> SendAsync(FcmNotification notification, CancellationToken cancellationToken)
    {
        if (InvalidTokens.Contains(notification.Token))
        {
            return Task.FromResult(new FcmSendResult(false, true, "unregistered"));
        }

        if (FailTransiently)
        {
            return Task.FromResult(new FcmSendResult(false, false, "unavailable"));
        }

        Sent.Add(notification);
        return Task.FromResult(new FcmSendResult(true, false, null));
    }
}
