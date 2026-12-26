namespace UpiMonitor.Application.Gmail;

public sealed class GoogleOAuthException : Exception
{
    public GoogleOAuthException()
        : this("Google did not complete the Gmail connection.")
    {
    }

    public GoogleOAuthException(string reason)
        : base(reason)
    {
        Reason = reason;
    }

    public GoogleOAuthException(Exception innerException)
        : base("Google did not complete the Gmail connection.", innerException)
    {
        Reason = "Google did not complete the Gmail connection.";
    }

    public string Reason { get; }
}
