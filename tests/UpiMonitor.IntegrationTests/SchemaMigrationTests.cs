using Microsoft.EntityFrameworkCore;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class SchemaMigrationTests : IAsyncLifetime
{
    private string _connectionString = string.Empty;

    public async Task InitializeAsync()
    {
        _connectionString = PostgresTestEnvironment.RequireConnectionString();
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Migration_creates_expected_tables()
    {
        await using var dbContext = CreateContext();
        var tables = await QueryStringsAsync(
            dbContext,
            """
            SELECT tablename
            FROM pg_tables
            WHERE schemaname = 'public'
            ORDER BY tablename
            """);

        Assert.Contains("users", tables);
        Assert.Contains("gmail_accounts", tables);
        Assert.Contains("ingested_messages", tables);
        Assert.Contains("transactions", tables);
        Assert.Contains("transaction_events", tables);
        Assert.Contains("devices", tables);
        Assert.Contains("notification_outbox", tables);
        Assert.Contains("notification_preferences", tables);
        Assert.Contains("oauth_states", tables);
        Assert.Contains("sync_jobs", tables);
        Assert.Contains("consent_records", tables);
        Assert.Contains("audit_events", tables);
        Assert.Contains("__EFMigrationsHistory", tables);
    }

    [Fact]
    public async Task Users_firebase_uid_is_unique()
    {
        await using var dbContext = CreateContext();
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        dbContext.Users.Add(CreateUser(firebaseUid));
        await dbContext.SaveChangesAsync();

        dbContext.Users.Add(CreateUser(firebaseUid));
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task User_can_have_only_one_connected_gmail_account()
    {
        await using var dbContext = CreateContext();
        var user = CreateUser($"uid-{Guid.NewGuid():N}");
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();

        dbContext.GmailAccounts.Add(CreateGmailAccount(user.Id, GmailConnectionStatus.Connected, "first@example.com"));
        await dbContext.SaveChangesAsync();

        dbContext.GmailAccounts.Add(CreateGmailAccount(user.Id, GmailConnectionStatus.Connected, "second@example.com"));
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Ingested_messages_are_unique_per_gmail_account_and_message_id()
    {
        await using var dbContext = CreateContext();
        var user = CreateUser($"uid-{Guid.NewGuid():N}");
        var account = CreateGmailAccount(user.Id, GmailConnectionStatus.Connected, $"{Guid.NewGuid():N}@example.com");
        dbContext.Users.Add(user);
        dbContext.GmailAccounts.Add(account);
        await dbContext.SaveChangesAsync();

        dbContext.IngestedMessages.Add(CreateMessage(account.Id, "gmail-message-1"));
        await dbContext.SaveChangesAsync();

        dbContext.IngestedMessages.Add(CreateMessage(account.Id, "gmail-message-1"));
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Device_token_hash_and_outbox_dedupe_key_are_unique()
    {
        await using var dbContext = CreateContext();
        var user = CreateUser($"uid-{Guid.NewGuid():N}");
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();

        var tokenHash = $"hash-{Guid.NewGuid():N}";
        dbContext.Devices.Add(CreateDevice(user.Id, tokenHash, "token-a"));
        await dbContext.SaveChangesAsync();

        dbContext.Devices.Add(CreateDevice(user.Id, tokenHash, "token-b"));
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
        dbContext.ChangeTracker.Clear();

        var dedupeKey = $"dedupe-{Guid.NewGuid():N}";
        dbContext.NotificationOutbox.Add(CreateOutboxItem(user.Id, dedupeKey));
        await dbContext.SaveChangesAsync();

        dbContext.NotificationOutbox.Add(CreateOutboxItem(user.Id, dedupeKey));
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }

    private static async Task<List<string>> QueryStringsAsync(AppDbContext dbContext, string sql)
    {
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        if (command.Connection!.State != System.Data.ConnectionState.Open)
        {
            await command.Connection.OpenAsync();
        }

        command.CommandText = sql;
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private static User CreateUser(string firebaseUid)
    {
        var now = DateTimeOffset.UtcNow;
        return new User
        {
            Id = Guid.NewGuid(),
            FirebaseUid = firebaseUid,
            Email = "user@example.com",
            CreatedAt = now,
            UpdatedAt = now,
            Status = UserStatus.Active
        };
    }

    private static GmailAccount CreateGmailAccount(Guid userId, GmailConnectionStatus status, string address)
    {
        var now = DateTimeOffset.UtcNow;
        return new GmailAccount
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            GoogleSubject = Guid.NewGuid().ToString("N"),
            GmailAddress = address,
            EncryptedRefreshToken = [1, 2, 3],
            TokenKeyVersion = "v1",
            GrantedScopes = ["https://www.googleapis.com/auth/gmail.readonly"],
            ConnectionStatus = status,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static IngestedMessage CreateMessage(Guid gmailAccountId, string gmailMessageId)
    {
        return new IngestedMessage
        {
            Id = Guid.NewGuid(),
            GmailAccountId = gmailAccountId,
            GmailMessageId = gmailMessageId,
            Classification = MessageClassification.Unknown,
            ProcessingStatus = MessageProcessingStatus.Received,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private static Device CreateDevice(Guid userId, string tokenHash, string token)
    {
        var now = DateTimeOffset.UtcNow;
        return new Device
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = DevicePlatform.Android,
            FcmToken = token,
            TokenHash = tokenHash,
            LastSeenAt = now,
            Status = DeviceStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static NotificationOutboxItem CreateOutboxItem(Guid userId, string dedupeKey)
    {
        var now = DateTimeOffset.UtcNow;
        return new NotificationOutboxItem
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NotificationType = "transaction_detected",
            DedupeKey = dedupeKey,
            PayloadVersion = "1",
            Status = OutboxStatus.Pending,
            AttemptCount = 0,
            NextAttemptAt = now,
            CreatedAt = now
        };
    }
}
