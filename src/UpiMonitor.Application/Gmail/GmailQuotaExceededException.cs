namespace UpiMonitor.Application.Gmail;

public sealed class GmailQuotaExceededException : Exception
{
    public GmailQuotaExceededException()
        : base("Gmail API quota was exceeded.")
    {
    }
}
