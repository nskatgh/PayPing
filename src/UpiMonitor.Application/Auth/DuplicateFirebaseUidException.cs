namespace UpiMonitor.Application.Auth;

public sealed class DuplicateFirebaseUidException : Exception
{
    public DuplicateFirebaseUidException()
        : base("A user with this Firebase UID already exists.")
    {
    }

    public DuplicateFirebaseUidException(Exception innerException)
        : base("A user with this Firebase UID already exists.", innerException)
    {
    }
}
