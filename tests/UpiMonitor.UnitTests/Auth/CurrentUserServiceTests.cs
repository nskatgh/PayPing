using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Auth;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.UnitTests.Auth;

public sealed class CurrentUserServiceTests
{
    [Fact]
    public async Task GetOrCreateAsync_creates_user_from_firebase_uid()
    {
        var repository = new InMemoryUserRepository();
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));
        var service = new CurrentUserService(repository, clock);

        var result = await service.GetOrCreateAsync("uid-1", "user@example.com", CancellationToken.None);

        Assert.Equal(CurrentUserAccess.Allowed, result.Access);
        Assert.NotNull(result.User);
        Assert.Equal("user@example.com", result.User.Email);
        Assert.Equal(UserStatus.Active, result.User.Status);
        Assert.Equal(clock.UtcNow, result.User.CreatedAt);
        Assert.Single(repository.Users);
        Assert.Equal("uid-1", repository.Users[0].FirebaseUid);
        Assert.Contains(repository.Users[0].AuditEvents, audit => audit.Action == "user.provisioned");
    }

    [Fact]
    public async Task GetOrCreateAsync_returns_existing_user_and_updates_email()
    {
        var repository = new InMemoryUserRepository();
        var createdAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        repository.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            FirebaseUid = "uid-1",
            Email = "old@example.com",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
            Status = UserStatus.Active
        });

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));
        var service = new CurrentUserService(repository, clock);

        var result = await service.GetOrCreateAsync("uid-1", "new@example.com", CancellationToken.None);

        Assert.Equal(CurrentUserAccess.Allowed, result.Access);
        Assert.Equal(repository.Users[0].Id, result.User?.Id);
        Assert.Equal("new@example.com", result.User?.Email);
        Assert.Equal(clock.UtcNow, result.User?.UpdatedAt);
        Assert.Single(repository.Users);
    }

    [Theory]
    [InlineData(UserStatus.Deleted)]
    [InlineData(UserStatus.DeletionPending)]
    public async Task GetOrCreateAsync_rejects_unavailable_accounts(UserStatus status)
    {
        var repository = new InMemoryUserRepository();
        repository.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            FirebaseUid = "uid-1",
            Email = "user@example.com",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            Status = status
        });

        var service = new CurrentUserService(repository, new FixedClock(DateTimeOffset.UtcNow));

        var result = await service.GetOrCreateAsync("uid-1", "user@example.com", CancellationToken.None);

        Assert.Equal(CurrentUserAccess.AccountUnavailable, result.Access);
        Assert.Null(result.User);
    }

    [Fact]
    public async Task GetOrCreateAsync_ignores_blank_email()
    {
        var repository = new InMemoryUserRepository();
        var service = new CurrentUserService(repository, new FixedClock(DateTimeOffset.UtcNow));

        var result = await service.GetOrCreateAsync("uid-1", "  ", CancellationToken.None);

        Assert.Null(result.User?.Email);
    }

    private sealed class FixedClock : IClock
    {
        public FixedClock(DateTimeOffset utcNow)
        {
            UtcNow = utcNow;
        }

        public DateTimeOffset UtcNow { get; }
    }

    private sealed class InMemoryUserRepository : IUserRepository
    {
        public List<User> Users { get; } = [];

        public Task<User?> FindByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken)
        {
            return Task.FromResult(Users.SingleOrDefault(user => user.FirebaseUid == firebaseUid));
        }

        public Task AddAsync(User user, CancellationToken cancellationToken)
        {
            if (Users.Any(existing => existing.FirebaseUid == user.FirebaseUid))
            {
                throw new DuplicateFirebaseUidException();
            }

            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            return Task.FromResult(Users.SingleOrDefault(user => user.Id == userId));
        }
    }
}
