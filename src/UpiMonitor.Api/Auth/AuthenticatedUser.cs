using System.Security.Claims;
using UpiMonitor.Api.Authentication;
using UpiMonitor.Application.Auth;

namespace UpiMonitor.Api.Auth;

internal static class AuthenticatedUser
{
    public static async Task<CurrentUserResult?> ResolveAsync(
        ClaimsPrincipal principal,
        ICurrentUserService currentUserService,
        CancellationToken cancellationToken)
    {
        var firebaseUid = principal.FindFirstValue(FirebaseAuthenticationDefaults.FirebaseUidClaim)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(firebaseUid))
        {
            return null;
        }

        var email = principal.FindFirstValue(ClaimTypes.Email);
        return await currentUserService
            .GetOrCreateAsync(firebaseUid, email, cancellationToken)
            .ConfigureAwait(false);
    }
}
