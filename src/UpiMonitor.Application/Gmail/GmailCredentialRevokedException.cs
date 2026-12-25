namespace UpiMonitor.Application.Gmail;

public sealed class GmailCredentialRevokedException : Exception
{
    public GmailCredentialRevokedException()
        : base("The Gmail credential is no longer valid.")
    {
    }
}
