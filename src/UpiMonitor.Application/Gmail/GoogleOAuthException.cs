namespace UpiMonitor.Application.Gmail;

public sealed class GoogleOAuthException : Exception
{
    public GoogleOAuthException()
        : base("Google OAuth request failed.")
    {
    }

    public GoogleOAuthException(Exception innerException)
        : base("Google OAuth request failed.", innerException)
    {
    }
}
