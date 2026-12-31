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
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class GmailOAuthEndpointTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Connect_session_requires_authentication()
    {
        using var factory = new GmailApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/v1/gmail/connect-sessions", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Connect_session_returns_google_authorization_url()
    {
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "connect-token", "uid-connect");

        var response = await client.PostAsync("/api/v1/gmail/connect-sessions", content: null);
        var payload = await response.Content.ReadFromJsonAsync<ConnectSessionPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Contains("https://accounts.google.com/o/oauth2/v2/auth?", payload.AuthorizationUrl, StringComparison.Ordinal);
        Assert.Contains("gmail.readonly", payload.AuthorizationUrl, StringComparison.Ordinal);
        Assert.Contains("openid", payload.AuthorizationUrl, StringComparison.Ordinal);
        Assert.Contains("prompt=consent%20select_account", payload.AuthorizationUrl, StringComparison.Ordinal);
        Assert.DoesNotContain("login_hint=", payload.AuthorizationUrl, StringComparison.Ordinal);
        Assert.Contains("code_challenge=", payload.AuthorizationUrl, StringComparison.Ordinal);
        Assert.DoesNotContain("refresh_token", payload.AuthorizationUrl, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Callback_rejects_reused_state()
    {
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "reuse-token", $"uid-{Guid.NewGuid():N}");
        var session = await CreateSessionAsync(client);
        var state = GetQueryValue(session.AuthorizationUrl, "state");

        var first = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        var second = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
    }

    [Fact]
    public async Task Web_connect_session_redirects_callback_to_the_pwa()
    {
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "web-connect-token", $"uid-{Guid.NewGuid():N}");
        var sessionResponse = await client.PostAsync("/api/v1/gmail/connect-sessions?client=web", content: null);
        var session = await sessionResponse.Content.ReadFromJsonAsync<ConnectSessionPayload>();
        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
        Assert.NotNull(session);
        var state = GetQueryValue(session.AuthorizationUrl, "state");
        Assert.EndsWith(".web", state, StringComparison.Ordinal);

        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("https://app.payping.cimmple.com/gmail/connected", callback.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Web_callback_redirects_failures_to_the_pwa()
    {
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "web-fail-token", $"uid-{Guid.NewGuid():N}");
        var sessionResponse = await client.PostAsync("/api/v1/gmail/connect-sessions?client=web", content: null);
        var session = await sessionResponse.Content.ReadFromJsonAsync<ConnectSessionPayload>();
        Assert.NotNull(session);
        var state = GetQueryValue(session.AuthorizationUrl, "state");

        var callback = await client.GetAsync($"/oauth/google/callback?error=access_denied&state={Uri.EscapeDataString(state)}");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.StartsWith("https://app.payping.cimmple.com/gmail/connect-error?reason=", callback.Headers.Location?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Callback_rejects_expired_state()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "expired-token", firebaseUid);
        await client.GetAsync("/api/v1/me");

        var rawState = $"expired-{Guid.NewGuid():N}";
        await using (var dbContext = CreateContext())
        {
            var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
            dbContext.OAuthStates.Add(new OAuthState
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                StateHash = HashState(rawState),
                CodeVerifierEncrypted = [1, 2, 3],
                CodeVerifierKeyVersion = "v1",
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1),
                CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-11)
            });
            await dbContext.SaveChangesAsync();
        }

        var response = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={rawState}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Callback_shows_google_failure_reason()
    {
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.ExchangeFailureReason = "Google token exchange failed (invalid_client).";
        using var client = CreateAuthenticatedClient(factory, "google-fail-token", $"uid-{Guid.NewGuid():N}");
        var session = await CreateSessionAsync(client);
        var state = GetQueryValue(session.AuthorizationUrl, "state");

        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        var html = await callback.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, callback.StatusCode);
        Assert.Contains("Google token exchange failed (invalid_client).", html, StringComparison.Ordinal);
        Assert.DoesNotContain("auth-code", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Successful_callback_stores_encrypted_refresh_token()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.RefreshToken = "plain-refresh-token";
        using var client = CreateAuthenticatedClient(factory, "success-token", firebaseUid);
        var session = await CreateSessionAsync(client);
        var state = GetQueryValue(session.AuthorizationUrl, "state");

        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        var connectionResponse = await client.GetAsync("/api/v1/gmail/connection");
        var connection = await connectionResponse.Content.ReadFromJsonAsync<ConnectionPayload>();

        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Equal(HttpStatusCode.OK, connectionResponse.StatusCode);
        Assert.Equal("connected", connection?.Status);
        Assert.Equal("gmail-user@example.com", connection?.GmailAddress);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        Assert.Equal(GmailConnectionStatus.Connected, account.ConnectionStatus);
        Assert.NotNull(account.EncryptedRefreshToken);
        Assert.DoesNotContain(
            "plain-refresh-token",
            Encoding.UTF8.GetString(account.EncryptedRefreshToken),
            StringComparison.Ordinal);
        Assert.Equal("v1", account.TokenKeyVersion);
        Assert.Equal("history-1", account.LastHistoryId);
        Assert.NotNull(account.WatchExpirationAt);
        Assert.Equal(1, factory.Gmail.WatchCount);
    }

    [Fact]
    public async Task Disconnect_requires_authentication()
    {
        using var factory = new GmailApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.DeleteAsync("/api/v1/gmail/connection");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Disconnect_stops_watch_revokes_token_and_clears_connection()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "disconnect-token", firebaseUid);
        var session = await CreateSessionAsync(client);
        var state = GetQueryValue(session.AuthorizationUrl, "state");
        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);

        var disconnect = await client.DeleteAsync("/api/v1/gmail/connection");
        var connectionResponse = await client.GetAsync("/api/v1/gmail/connection");
        var connection = await connectionResponse.Content.ReadFromJsonAsync<ConnectionPayload>();

        Assert.Equal(HttpStatusCode.NoContent, disconnect.StatusCode);
        Assert.Equal("disconnected", connection?.Status);
        Assert.Equal(1, factory.Gmail.StopCount);
        Assert.Equal(1, factory.Google.RevokeCount);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        Assert.Equal(GmailConnectionStatus.Disconnected, account.ConnectionStatus);
        Assert.Null(account.EncryptedRefreshToken);
        Assert.Null(account.WatchExpirationAt);
    }

    [Fact]
    public async Task Watch_renewal_marks_reconnect_required_when_refresh_token_is_revoked()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "renew-token", firebaseUid);
        var session = await CreateSessionAsync(client);
        var state = GetQueryValue(session.AuthorizationUrl, "state");
        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);

        factory.Google.RefreshRevoked = true;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var watchService = scope.ServiceProvider.GetRequiredService<IGmailWatchService>();
            await using var dbContext = CreateContext();
            var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
            var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
            account.WatchExpirationAt = DateTimeOffset.UtcNow.AddHours(1);
            await dbContext.SaveChangesAsync();
            await watchService.RenewDueWatchesAsync(CancellationToken.None);
        }

        var connectionResponse = await client.GetAsync("/api/v1/gmail/connection");
        var connection = await connectionResponse.Content.ReadFromJsonAsync<ConnectionPayload>();
        Assert.Equal("reconnect_required", connection?.Status);
    }

    [Fact]
    public async Task Watch_renewal_extends_expiration_for_due_connected_accounts()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "renew-ok-token", firebaseUid);
        var session = await CreateSessionAsync(client);
        var state = GetQueryValue(session.AuthorizationUrl, "state");
        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);

        var renewedExpiration = DateTimeOffset.UtcNow.AddDays(7);
        factory.Gmail.Expiration = renewedExpiration;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var watchService = scope.ServiceProvider.GetRequiredService<IGmailWatchService>();
            await using var dbContext = CreateContext();
            var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
            var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
            account.WatchExpirationAt = DateTimeOffset.UtcNow.AddHours(1);
            await dbContext.SaveChangesAsync();
            var renewed = await watchService.RenewDueWatchesAsync(CancellationToken.None);
            Assert.True(renewed >= 1);
        }

        await using var verifyContext = CreateContext();
        var verifiedUser = await verifyContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var verifiedAccount = await verifyContext.GmailAccounts.SingleAsync(entity => entity.UserId == verifiedUser.Id);
        Assert.Equal(GmailConnectionStatus.Connected, verifiedAccount.ConnectionStatus);
        Assert.NotNull(verifiedAccount.WatchExpirationAt);
        Assert.True(verifiedAccount.WatchExpirationAt > DateTimeOffset.UtcNow.AddDays(6));
        Assert.Equal(2, factory.Gmail.WatchCount);
    }

    [Fact]
    public async Task Connection_is_disconnected_before_oauth()
    {
        using var factory = new GmailApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "status-token", $"uid-{Guid.NewGuid():N}");

        var response = await client.GetAsync("/api/v1/gmail/connection");
        var payload = await response.Content.ReadFromJsonAsync<ConnectionPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("disconnected", payload?.Status);
    }

    private static HttpClient CreateAuthenticatedClient(GmailApiFactory factory, string token, string firebaseUid)
    {
        factory.Tokens.Verifier.Add(token, new FirebaseIdentity(firebaseUid, $"{firebaseUid}@example.com"));
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<ConnectSessionPayload> CreateSessionAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/v1/gmail/connect-sessions", content: null);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ConnectSessionPayload>();
        Assert.NotNull(payload);
        return payload;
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

    private static string HashState(string state)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }
}

public sealed class GmailApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly string _masterKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public GmailApiFactory(string connectionString)
    {
        _connectionString = connectionString;
        Tokens = new FakeFirebaseTokenStore();
        Google = new FakeGoogleOAuthClient();
        Gmail = new FakeGmailApiClient();
        Fcm = new FakeFcmSender();
        SessionRevoker = new FakeFirebaseSessionRevoker();
    }

    public FakeFirebaseTokenStore Tokens { get; }

    public FakeGoogleOAuthClient Google { get; }

    public FakeGmailApiClient Gmail { get; }

    public FakeFcmSender Fcm { get; }

    public FakeFirebaseSessionRevoker SessionRevoker { get; }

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
        builder.UseSetting("PublicUrls:PwaBaseUrl", "https://app.payping.cimmple.com");
        builder.ConfigureServices(services =>
        {
            ReplaceSingleton<IFirebaseIdTokenVerifier>(services, Tokens.Verifier);
            ReplaceSingleton<IGoogleOAuthClient>(services, Google);
            ReplaceSingleton<IGmailApiClient>(services, Gmail);
            ReplaceSingleton<IFcmSender>(services, Fcm);
            ReplaceSingleton<IFirebaseSessionRevoker>(services, SessionRevoker);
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

public sealed class FakeGoogleOAuthClient : IGoogleOAuthClient
{
    public string RefreshToken { get; set; } = "refresh-token";

    public string? ExchangeFailureReason { get; set; }

    public string Scope { get; set; } = GoogleOAuthOptions.GmailReadonlyScope;

    public string Subject { get; set; } = "google-subject-1";

    public string Email { get; set; } = "gmail-user@example.com";

    public Task<GoogleTokenExchangeResult> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        string redirectUri,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(ExchangeFailureReason))
        {
            throw new GoogleOAuthException(ExchangeFailureReason);
        }

        return Task.FromResult(new GoogleTokenExchangeResult("access-token", RefreshToken, Scope, "Bearer"));
    }

    public Task<GoogleAccountIdentity> GetAccountIdentityAsync(string accessToken, CancellationToken cancellationToken)
    {
        return Task.FromResult(new GoogleAccountIdentity(Subject, Email));
    }

    public bool RefreshRevoked { get; set; }

    public int RevokeCount { get; private set; }

    public Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (RefreshRevoked)
        {
            throw new GmailCredentialRevokedException();
        }

        return Task.FromResult("access-token");
    }

    public Task RevokeTokenAsync(string token, CancellationToken cancellationToken)
    {
        RevokeCount++;
        return Task.CompletedTask;
    }
}

public sealed class FakeGmailApiClient : IGmailApiClient
{
    public int WatchCount { get; private set; }

    public int StopCount { get; private set; }

    public DateTimeOffset Expiration { get; set; } = DateTimeOffset.UtcNow.AddDays(7);

    public Task<GmailWatchResult> WatchAsync(string accessToken, string topicName, CancellationToken cancellationToken)
    {
        WatchCount++;
        return Task.FromResult(new GmailWatchResult("history-1", Expiration));
    }

    public Task StopWatchAsync(string accessToken, CancellationToken cancellationToken)
    {
        StopCount++;
        return Task.CompletedTask;
    }

    public string ProfileHistoryId { get; set; } = "history-profile";

    public bool HistoryExpired { get; set; }

    public List<string> HistoryMessageIds { get; } = [];

    public List<string> LookbackMessageIds { get; } = [];

    public Dictionary<string, GmailMessageMetadata> Messages { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, GmailMessageContent> Contents { get; } = new(StringComparer.Ordinal);

    public int HistoryListCount { get; private set; }

    public int MessageListCount { get; private set; }

    public int MetadataGetCount { get; private set; }

    public Task<GmailProfile> GetProfileAsync(string accessToken, CancellationToken cancellationToken)
    {
        return Task.FromResult(new GmailProfile("gmail-user@example.com", ProfileHistoryId));
    }

    public Task<GmailHistoryPage> ListHistoryAsync(
        string accessToken,
        string startHistoryId,
        string? pageToken,
        CancellationToken cancellationToken)
    {
        HistoryListCount++;
        if (HistoryExpired)
        {
            throw new GmailHistoryExpiredException();
        }

        if (PaginateHistory && string.IsNullOrWhiteSpace(pageToken) && HistoryMessageIds.Count > 1)
        {
            return Task.FromResult(new GmailHistoryPage([HistoryMessageIds[0]], "page-2", "history-2"));
        }

        IReadOnlyList<string> ids = PaginateHistory && pageToken == "page-2"
            ? HistoryMessageIds.Skip(1).ToList()
            : string.IsNullOrWhiteSpace(pageToken) ? HistoryMessageIds : [];
        return Task.FromResult(new GmailHistoryPage(ids, null, "history-2"));
    }

    public bool PaginateHistory { get; set; }

    public Task<GmailMessageListPage> ListMessagesAsync(
        string accessToken,
        string query,
        string? pageToken,
        CancellationToken cancellationToken)
    {
        MessageListCount++;
        IReadOnlyList<string> ids = string.IsNullOrWhiteSpace(pageToken) ? LookbackMessageIds : [];
        return Task.FromResult(new GmailMessageListPage(ids, null));
    }

    public Task<GmailMessageMetadata?> GetMessageMetadataAsync(
        string accessToken,
        string messageId,
        CancellationToken cancellationToken)
    {
        MetadataGetCount++;
        if (Messages.TryGetValue(messageId, out var metadata))
        {
            return Task.FromResult<GmailMessageMetadata?>(metadata);
        }

        return Task.FromResult<GmailMessageMetadata?>(
            new GmailMessageMetadata(messageId, "thread-1", DateTimeOffset.UtcNow, "Bank <alerts@bank.example>", "UPI credit"));
    }

    public Task<GmailMessageContent?> GetMessageContentAsync(
        string accessToken,
        string messageId,
        CancellationToken cancellationToken)
    {
        if (Contents.TryGetValue(messageId, out var content))
        {
            return Task.FromResult<GmailMessageContent?>(content);
        }

        if (Messages.TryGetValue(messageId, out var metadata))
        {
            return Task.FromResult<GmailMessageContent?>(
                new GmailMessageContent(
                    metadata.MessageId,
                    metadata.ThreadId,
                    metadata.InternalDate,
                    metadata.From,
                    metadata.Subject,
                    metadata.Subject ?? string.Empty));
        }

        return Task.FromResult<GmailMessageContent?>(
            new GmailMessageContent(
                messageId,
                "thread-1",
                DateTimeOffset.UtcNow,
                "Bank <alerts@bank.example>",
                "UPI credit",
                "UPI credit"));
    }
}

internal sealed record ConnectSessionPayload(string AuthorizationUrl, DateTimeOffset ExpiresAt);

internal sealed record ConnectionPayload(string Status, string? GmailAddress, string[] GrantedScopes);
