using UpiMonitor.Application.Abstractions;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Auth;

public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IUserRepository _users;
    private readonly IClock _clock;

    public CurrentUserService(IUserRepository users, IClock clock)
    {
        _users = users;
        _clock = clock;
    }

    public async Task<CurrentUserResult> GetOrCreateAsync(
        string firebaseUid,
        string? email,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firebaseUid);

        var existing = await _users.FindByFirebaseUidAsync(firebaseUid, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return await UpdateExistingAsync(existing, email, cancellationToken).ConfigureAwait(false);
        }

        var now = _clock.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            FirebaseUid = firebaseUid,
            Email = NormalizeEmail(email),
            CreatedAt = now,
            UpdatedAt = now,
            Status = UserStatus.Active
        };

        user.AuditEvents.Add(new AuditEvent
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Action = "user.provisioned",
            CreatedAt = now,
            User = user
        });

        try
        {
            await _users.AddAsync(user, cancellationToken).ConfigureAwait(false);
            return CurrentUserResult.Allowed(ToCurrentUser(user));
        }
        catch (DuplicateFirebaseUidException)
        {
            var raced = await _users.FindByFirebaseUidAsync(firebaseUid, cancellationToken).ConfigureAwait(false);
            if (raced is null)
            {
                throw;
            }

            return await UpdateExistingAsync(raced, email, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<CurrentUserResult> UpdateExistingAsync(
        User user,
        string? email,
        CancellationToken cancellationToken)
    {
        if (user.Status is UserStatus.Deleted or UserStatus.DeletionPending)
        {
            return CurrentUserResult.AccountUnavailable();
        }

        var normalizedEmail = NormalizeEmail(email);
        if (!string.Equals(user.Email, normalizedEmail, StringComparison.Ordinal) && normalizedEmail is not null)
        {
            user.Email = normalizedEmail;
            user.UpdatedAt = _clock.UtcNow;
            await _users.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return CurrentUserResult.Allowed(ToCurrentUser(user));
    }

    private static CurrentUser ToCurrentUser(User user)
    {
        return new CurrentUser(user.Id, user.Email, user.Status, user.CreatedAt, user.UpdatedAt);
    }

    private static string? NormalizeEmail(string? email)
    {
        return string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }
}
