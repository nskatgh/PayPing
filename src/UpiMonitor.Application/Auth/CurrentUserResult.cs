namespace UpiMonitor.Application.Auth;

public sealed record CurrentUserResult(CurrentUserAccess Access, CurrentUser? User)
{
    public static CurrentUserResult Allowed(CurrentUser user) => new(CurrentUserAccess.Allowed, user);

    public static CurrentUserResult AccountUnavailable() => new(CurrentUserAccess.AccountUnavailable, null);
}
