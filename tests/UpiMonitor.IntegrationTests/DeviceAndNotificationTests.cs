using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Api;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Application.Notifications;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class DeviceAndNotificationTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Device_registration_requires_authentication()
    {
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/devices", new { platform = "android", fcmToken = "token-1" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_and_deactivate_device_for_authenticated_user()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "device-token", firebaseUid);
        await client.GetAsync("/api/v1/me");

        var registered = await client.PostAsJsonAsync(
            "/api/v1/devices",
            new { platform = "android", fcmToken = $"fcm-{firebaseUid}", appVersion = "1.0.0" });
        var payload = await registered.Content.ReadFromJsonAsync<DevicePayload>();

        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal("android", payload.Platform);
        Assert.Equal("active", payload.Status);
        Assert.DoesNotContain("fcm-", await registered.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var webRegistered = await client.PostAsJsonAsync(
            "/api/v1/devices",
            new { platform = "web", fcmToken = $"web-fcm-{firebaseUid}", appVersion = "1.0.0" });
        var webPayload = await webRegistered.Content.ReadFromJsonAsync<DevicePayload>();
        Assert.Equal(HttpStatusCode.OK, webRegistered.StatusCode);
        Assert.NotNull(webPayload);
        Assert.Equal("web", webPayload.Platform);

        var deleted = await client.DeleteAsync($"/api/v1/devices/{payload.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var device = await dbContext.Devices.SingleAsync(entity => entity.Id == payload.Id);
        Assert.Equal(DeviceStatus.Revoked, device.Status);
        var webDevice = await dbContext.Devices.SingleAsync(entity => entity.Id == webPayload.Id);
        Assert.Equal(DeviceStatus.Active, webDevice.Status);
        Assert.Equal(DevicePlatform.Web, webDevice.Platform);
    }

    [Fact]
    public async Task Delete_hides_another_users_device()
    {
        var aliceUid = $"uid-{Guid.NewGuid():N}";
        var bobUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var alice = CreateAuthenticatedClient(factory, "alice-device", aliceUid);
        using var bob = CreateAuthenticatedClient(factory, "bob-device", bobUid);
        await alice.GetAsync("/api/v1/me");
        await bob.GetAsync("/api/v1/me");

        var registered = await alice.PostAsJsonAsync(
            "/api/v1/devices",
            new { platform = "ios", fcmToken = $"fcm-{aliceUid}" });
        var payload = await registered.Content.ReadFromJsonAsync<DevicePayload>();
        Assert.NotNull(payload);

        var hidden = await bob.DeleteAsync($"/api/v1/devices/{payload.Id}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task Parsed_transaction_enqueues_outbox_and_dispatch_sends_minimal_fcm_payload()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateHdfcFactory(firebaseUid, "msg-notify", CreditBody("607849761901"));
        using var client = CreateGmailClient(factory, "notify-token", firebaseUid);
        await ConnectGmailAsync(client);
        var registered = await client.PostAsJsonAsync(
            "/api/v1/devices",
            new { platform = "android", fcmToken = $"fcm-{firebaseUid}" });
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);

        await ProcessDueJobsAsync(factory);
        await ProcessOutboxAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var transaction = await dbContext.Transactions.SingleAsync(entity => entity.UserId == user.Id);
        var outbox = await dbContext.NotificationOutbox.SingleAsync(entity => entity.UserId == user.Id);

        Assert.Equal(OutboxStatus.Sent, outbox.Status);
        Assert.Equal(transaction.Id, outbox.TransactionId);
        var sent = Assert.Single(factory.Fcm.Sent, notification => notification.Token == $"fcm-{firebaseUid}");
        Assert.Equal("PayPing", sent.Title);
        Assert.Contains("Credit detected", sent.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("sender@upi", sent.Body, StringComparison.Ordinal);
        Assert.Equal(transaction.Id.ToString("D"), sent.Data["transactionId"]);
        Assert.False(sent.Data.ContainsKey("upiId"));
    }

    [Fact]
    public async Task Duplicate_sync_does_not_enqueue_duplicate_notifications()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateHdfcFactory(firebaseUid, "msg-dup-notify", CreditBody("607849761902"));
        using var client = CreateGmailClient(factory, "dup-notify", firebaseUid);
        await ConnectGmailAsync(client);
        await client.PostAsJsonAsync("/api/v1/devices", new { platform = "android", fcmToken = $"fcm-{firebaseUid}" });
        await ProcessDueJobsAsync(factory);
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        Assert.Equal(1, await dbContext.NotificationOutbox.CountAsync(entity => entity.UserId == user.Id));
    }

    [Fact]
    public async Task Invalid_fcm_token_is_deactivated()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateHdfcFactory(firebaseUid, "msg-invalid", CreditBody("607849761903"));
        factory.Fcm.InvalidTokens.Add($"fcm-{firebaseUid}");
        using var client = CreateGmailClient(factory, "invalid-token", firebaseUid);
        await ConnectGmailAsync(client);
        await client.PostAsJsonAsync("/api/v1/devices", new { platform = "android", fcmToken = $"fcm-{firebaseUid}" });
        await ProcessDueJobsAsync(factory);
        await ProcessOutboxAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var device = await dbContext.Devices.SingleAsync(entity => entity.UserId == user.Id);
        var outbox = await dbContext.NotificationOutbox.SingleAsync(entity => entity.UserId == user.Id);

        Assert.Equal(DeviceStatus.Invalid, device.Status);
        Assert.Equal(OutboxStatus.Sent, outbox.Status);
        Assert.Equal("unregistered", outbox.LastErrorCode);
        Assert.Empty(factory.Fcm.Sent);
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

    private async Task EnqueueJobAsync(string firebaseUid)
    {
        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var job = await dbContext.SyncJobs.SingleAsync(entity => entity.GmailAccountId == account.Id);
        job.Status = SyncJobStatus.Pending;
        job.LeaseOwner = null;
        job.LeaseExpiresAt = null;
        job.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync();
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

internal sealed record DevicePayload(
    Guid Id,
    string Platform,
    string? AppVersion,
    string Status,
    DateTimeOffset LastSeenAt);
