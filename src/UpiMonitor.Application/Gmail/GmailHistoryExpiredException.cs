namespace UpiMonitor.Application.Gmail;

public sealed class GmailHistoryExpiredException : Exception
{
    public GmailHistoryExpiredException()
        : base("The Gmail history checkpoint is no longer valid.")
    {
    }
}
