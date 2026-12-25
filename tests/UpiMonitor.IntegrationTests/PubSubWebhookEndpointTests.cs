using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Api;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class PubSubWebhookEndpointTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Webhook_requires_pubsub_bearer_token()
    {
        using var factory = new PubSubApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/webhooks/google/pubsub", JsonBody(CreatePushBody()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Webhook_rejects_invalid_token()
    {
        using var factory = new PubSubApiFactory(_connectionString);
        factory.Tokens.Accept = false;
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "bad-token");

        var response = await client.PostAsync("/webhooks/google/pubsub", JsonBody(CreatePushBody()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Webhook_enqueues_durable_sync_job_for_connected_mailbox()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new PubSubApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "pubsub-connect", firebaseUid);
        await ConnectGmailAsync(client);

        using var webhook = factory.CreateClient();
        webhook.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "pubsub-token");
        var first = await webhook.PostAsync("/webhooks/google/pubsub", JsonBody(CreatePushBody()));
        var second = await webhook.PostAsync("/webhooks/google/pubsub", JsonBody(CreatePushBody()));

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var jobs = await dbContext.SyncJobs.Where(entity => entity.GmailAccountId == account.Id).ToListAsync();
        Assert.Single(jobs);
        Assert.Equal(SyncJobStatus.Pending, jobs[0].Status);
    }

    [Fact]
    public async Task Webhook_ignores_unknown_mailbox_without_creating_job()
    {
        using var factory = new PubSubApiFactory(_connectionString);
        using var webhook = factory.CreateClient();
        webhook.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "pubsub-token");

        var before = await CountJobsAsync();
        var response = await webhook.PostAsync(
            "/webhooks/google/pubsub",
            JsonBody(CreatePushBody("unknown@example.com")));
        var after = await CountJobsAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Disconnect_cancels_pending_sync_job()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new PubSubApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "pubsub-disconnect", firebaseUid);
        await ConnectGmailAsync(client);

        var disconnect = await client.DeleteAsync("/api/v1/gmail/connection");
        Assert.Equal(HttpStatusCode.NoContent, disconnect.StatusCode);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var job = await dbContext.SyncJobs.SingleAsync(entity => entity.GmailAccountId == account.Id);
        Assert.Equal(SyncJobStatus.Failed, job.Status);
    }

    private static HttpClient CreateAuthenticatedClient(PubSubApiFactory factory, string token, string firebaseUid)
    {
        factory.FirebaseTokens.Verifier.Add(token, new FirebaseIdentity(firebaseUid, $"{firebaseUid}@example.com"));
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

    private static StringContent JsonBody(string json)
    {
        return new StringContent(json, Encoding.UTF8, "application/json");
    }

    private static string CreatePushBody(string email = "gmail-user@example.com")
    {
        var json = $"{{\"emailAddress\":\"{email}\",\"historyId\":\"12345\"}}";
        var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return "{\"message\":{\"data\":\"" + data + "\",\"messageId\":\"99\"},\"subscription\":\"projects/cimmple-upi-monitor/subscriptions/gmail-watch-push\"}";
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

    private async Task<int> CountJobsAsync()
    {
        await using var dbContext = CreateContext();
        return await dbContext.SyncJobs.CountAsync();
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }
}

public sealed class PubSubApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly string _masterKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public PubSubApiFactory(string connectionString)
    {
        _connectionString = connectionString;
        FirebaseTokens = new FakeFirebaseTokenStore();
        Google = new FakeGoogleOAuthClient();
        Gmail = new FakeGmailApiClient();
        Tokens = new FakePubSubPushTokenVerifier();
    }

    public FakeFirebaseTokenStore FirebaseTokens { get; }

    public FakeGoogleOAuthClient Google { get; }

    public FakeGmailApiClient Gmail { get; }

    public FakePubSubPushTokenVerifier Tokens { get; }

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Postgres", _connectionString);
        builder.UseSetting("Firebase:ProjectId", "cimmple-upi-monitor");
        builder.UseSetting("GoogleOAuth:ClientId", "test-client.apps.googleusercontent.com");
        builder.UseSetting("GoogleOAuth:ClientSecret", "test-client-secret");
        builder.UseSetting("GoogleOAuth:RedirectUri", "http://localhost/oauth/google/callback");
        builder.UseSetting("TokenEncryption:MasterKey", _masterKey);
        builder.UseSetting("TokenEncryption:KeyVersion", "v1");
        builder.UseSetting("Gmail:WatchTopic", "projects/cimmple-upi-monitor/topics/gmail-watch");
        builder.UseSetting("PubSub:Audience", "https://api.payping.cimmple.com");
        builder.UseSetting("PubSub:PushServiceAccountEmail", "upimonitor-pubsub-push@cimmple-upi-monitor.iam.gserviceaccount.com");
        builder.UseSetting("PubSub:Subscription", "projects/cimmple-upi-monitor/subscriptions/gmail-watch-push");
        builder.ConfigureServices(services =>
        {
            ReplaceSingleton<IFirebaseIdTokenVerifier>(services, FirebaseTokens.Verifier);
            ReplaceSingleton<IGoogleOAuthClient>(services, Google);
            ReplaceSingleton<IGmailApiClient>(services, Gmail);
            ReplaceSingleton<IPubSubPushTokenVerifier>(services, Tokens);
        });
    }

    private static void ReplaceSingleton<TService>(IServiceCollection services, TService implementation)
        where TService : class
    {
        var existing = services.Where(descriptor => descriptor.ServiceType == typeof(TService)).ToList();
        foreach (var descriptor in existing)
        {
            services.Remove(descriptor);
        }

        services.AddSingleton(implementation);
    }
}

public sealed class FakePubSubPushTokenVerifier : IPubSubPushTokenVerifier
{
    public bool Accept { get; set; } = true;

    public Task<bool> VerifyAsync(string bearerToken, CancellationToken cancellationToken)
    {
        return Task.FromResult(Accept && bearerToken == "pubsub-token");
    }
}
