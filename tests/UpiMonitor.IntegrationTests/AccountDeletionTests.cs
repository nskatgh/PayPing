using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Application.Notifications;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class AccountDeletionTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Delete_me_requires_authentication()
    {
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.DeleteAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Delete_me_disables_account_and_blocks_later_reads()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "delete-token", firebaseUid);
        var created = await client.GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var deleted = await client.DeleteAsync("/api/v1/me");
        var payload = await deleted.Content.ReadFromJsonAsync<AccountDeletionPayload>();
        var later = await client.GetAsync("/api/v1/me");
        var transactions = await client.GetAsync("/api/v1/transactions");

        Assert.Equal(HttpStatusCode.Accepted, deleted.StatusCode);
        Assert.Equal("deletion_pending", payload?.Status);
        Assert.Equal(HttpStatusCode.Forbidden, later.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, transactions.StatusCode);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        Assert.Equal(UserStatus.DeletionPending, user.Status);
        Assert.Contains(
            await dbContext.AuditEvents.Where(entity => entity.UserId == user.Id).Select(entity => entity.Action).ToListAsync(),
            action => action == "user.deletion_requested");
    }

    [Fact]
    public async Task Delete_me_disconnects_gmail_cancels_notifications_and_wipes_personal_data()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateHdfcFactory(firebaseUid, "msg-delete", CreditBody("607849761911"));
        using var client = CreateGmailClient(factory, "delete-gmail", firebaseUid);
        await ConnectGmailAsync(client);
        await client.PostAsJsonAsync("/api/v1/devices", new { platform = "android", fcmToken = $"fcm-{firebaseUid}" });
        await ProcessDueJobsAsync(factory);

        Guid userId;
        await using (var beforeDelete = CreateContext())
        {
            userId = (await beforeDelete.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid)).Id;
        }

        var delete = await client.DeleteAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.Accepted, delete.StatusCode);
        Assert.Equal(1, factory.Gmail.StopCount);
        Assert.Equal(1, factory.Google.RevokeCount);
        Assert.Contains(firebaseUid, factory.SessionRevoker.RevokedUids);

        await ProcessOutboxAsync(factory);
        Assert.Empty(factory.Fcm.Sent);

        await ProcessDeletionsAsync(factory);

        await using var dbContext = CreateContext();
        var tombstone = await dbContext.Users.SingleAsync(entity => entity.Id == userId);
        Assert.Equal(UserStatus.Deleted, tombstone.Status);
        Assert.Equal($"deleted:{userId:N}", tombstone.FirebaseUid);
        Assert.Null(tombstone.Email);
        Assert.Equal(0, await dbContext.GmailAccounts.CountAsync(entity => entity.UserId == userId));
        Assert.Equal(0, await dbContext.Transactions.CountAsync(entity => entity.UserId == userId));
        Assert.Equal(0, await dbContext.Devices.CountAsync(entity => entity.UserId == userId));
        Assert.Equal(0, await dbContext.NotificationOutbox.CountAsync(entity => entity.UserId == userId));
        Assert.Contains(
            await dbContext.AuditEvents.Where(entity => entity.UserId == userId).Select(entity => entity.Action).ToListAsync(),
            action => action == "user.deletion_completed");

        using var freshClient = CreateGmailClient(factory, "delete-gmail-again", firebaseUid);
        var reprovisioned = await freshClient.GetAsync("/api/v1/me");
        var profile = await reprovisioned.Content.ReadFromJsonAsync<CurrentUserPayload>();
        Assert.Equal(HttpStatusCode.OK, reprovisioned.StatusCode);
        Assert.NotEqual(userId, profile?.Id);
        Assert.Equal("active", profile?.Status);
    }

    [Fact]
    public async Task Delete_me_is_idempotent_while_deletion_is_pending()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "delete-again", firebaseUid);
        await client.GetAsync("/api/v1/me");

        var first = await client.DeleteAsync("/api/v1/me");
        var second = await client.DeleteAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
    }

    private GmailApiFactory CreateHdfcFactory(string firebaseUid, string messageId, string body)
    {
        var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        factory.Gmail.LookbackMessageIds.Add(messageId);
        factory.Gmail.Messages[messageId] = new GmailMessageMetadata(
            messageId,
            "thread-1",
            DateTimeOffset.UtcNow,
            "HDFC Bank <alerts@hdfcbank.net>",
            "UPI txn alert");
        factory.Gmail.Contents[messageId] = new GmailMessageContent(
            messageId,
            "thread-1",
            DateTimeOffset.UtcNow,
            "HDFC Bank <alerts@hdfcbank.net>",
            "UPI txn alert",
            body);
        return factory;
    }

    private static string CreditBody(string utr)
    {
        return $"Dear Customer, Rs.86.00 is successfully credited to your account **2732 by VPA sender@upi TEST USER on 20-03-26. Your UPI transaction reference number is {utr}.";
    }

    private static HttpClient CreateAuthenticatedClient(AuthenticatedApiFactory factory, string token, string firebaseUid)
    {
        factory.Tokens.Verifier.Add(token, new FirebaseIdentity(firebaseUid, $"{firebaseUid}@example.com"));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static HttpClient CreateGmailClient(GmailApiFactory factory, string token, string firebaseUid)
    {
        factory.Tokens.Verifier.Add(token, new FirebaseIdentity(firebaseUid, $"{firebaseUid}@example.com"));
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task ConnectGmailAsync(HttpClient client)
    {
        var sessionResponse = await client.PostAsync("/api/v1/gmail/connect-sessions", content: null);
        sessionResponse.EnsureSuccessStatusCode();
        var session = await sessionResponse.Content.ReadFromJsonAsync<ConnectSessionPayload>();
        Assert.NotNull(session);
        var state = GetQueryValue(session.AuthorizationUrl, "state");
        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
    }

    private static async Task ProcessDueJobsAsync(GmailApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var syncService = scope.ServiceProvider.GetRequiredService<IGmailHistorySyncService>();
        await syncService.ProcessDueJobsAsync(CancellationToken.None);
    }

    private static async Task ProcessOutboxAsync(GmailApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<INotificationDispatchService>();
        await dispatcher.ProcessDueAsync(CancellationToken.None);
    }

    private static async Task ProcessDeletionsAsync(GmailApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var deletion = scope.ServiceProvider.GetRequiredService<IAccountDeletionService>();
        await deletion.ProcessPendingAsync(CancellationToken.None);
    }

    private static string GetQueryValue(string url, string key)
    {
        var uri = new Uri(url);
        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in query)
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && Uri.UnescapeDataString(parts[0]) == key)
            {
                return Uri.UnescapeDataString(parts[1]);
            }
        }

        throw new InvalidOperationException($"Query value '{key}' was not found.");
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }
}

internal sealed record AccountDeletionPayload(string Status);
