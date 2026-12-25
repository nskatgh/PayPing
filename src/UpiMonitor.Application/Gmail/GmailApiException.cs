namespace UpiMonitor.Application.Gmail;

public sealed class GmailApiException : Exception
{
    public GmailApiException()
        : base("Gmail API request failed.")
    {
    }
}
