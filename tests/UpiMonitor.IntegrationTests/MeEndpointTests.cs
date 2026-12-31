using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Api;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Auth;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class MeEndpointTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Get_me_without_token_returns_unauthorized()
    {
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_me_with_invalid_token_returns_unauthorized()
    {
        using var factory = new AuthenticatedApiFactory(_connectionString);
        factory.Tokens.Verifier.Add("valid-token", new FirebaseIdentity("uid-valid", "valid@example.com"));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");

        var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_me_provisions_user_from_firebase_token()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        factory.Tokens.Verifier.Add("alice-token", new FirebaseIdentity(firebaseUid, "alice@example.com"));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "alice-token");

        var response = await client.GetAsync("/api/v1/me?userId=someone-else");
        var payload = await response.Content.ReadFromJsonAsync<CurrentUserPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal("alice@example.com", payload.Email);
        Assert.Equal("active", payload.Status);

        await using var dbContext = CreateContext();
        var users = await dbContext.Users.Where(user => user.FirebaseUid == firebaseUid).ToListAsync();
        Assert.Single(users);
        Assert.Equal(payload.Id, users[0].Id);
        Assert.Equal(UserStatus.Active, users[0].Status);
    }

    [Fact]
    public async Task Get_me_returns_same_user_on_repeat_calls()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        factory.Tokens.Verifier.Add("repeat-token", new FirebaseIdentity(firebaseUid, "repeat@example.com"));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "repeat-token");

        var first = await (await client.GetAsync("/api/v1/me")).Content.ReadFromJsonAsync<CurrentUserPayload>();
        var second = await (await client.GetAsync("/api/v1/me")).Content.ReadFromJsonAsync<CurrentUserPayload>();

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first.Id, second.Id);

        await using var dbContext = CreateContext();
        Assert.Equal(1, await dbContext.Users.CountAsync(user => user.FirebaseUid == firebaseUid));
    }

    [Fact]
    public async Task Get_me_keeps_users_isolated_by_token_identity()
    {
        var aliceUid = $"uid-{Guid.NewGuid():N}";
        var bobUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        factory.Tokens.Verifier.Add("alice-token", new FirebaseIdentity(aliceUid, "alice@example.com"));
        factory.Tokens.Verifier.Add("bob-token", new FirebaseIdentity(bobUid, "bob@example.com"));
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "alice-token");
        var alice = await (await client.GetAsync("/api/v1/me")).Content.ReadFromJsonAsync<CurrentUserPayload>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "bob-token");
        var bob = await (await client.GetAsync("/api/v1/me")).Content.ReadFromJsonAsync<CurrentUserPayload>();

        Assert.NotNull(alice);
        Assert.NotNull(bob);
        Assert.NotEqual(alice.Id, bob.Id);
        Assert.Equal("alice@example.com", alice.Email);
        Assert.Equal("bob@example.com", bob.Email);
    }

    [Fact]
    public async Task Get_me_returns_forbidden_for_deleted_user()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        factory.Tokens.Verifier.Add("deleted-token", new FirebaseIdentity(firebaseUid, "deleted@example.com"));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "deleted-token");

        var created = await client.GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        await using (var dbContext = CreateContext())
        {
            var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
            user.Status = UserStatus.Deleted;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync();
        }

        var response = await client.GetAsync("/api/v1/me");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("stack", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Real_verifier_rejects_malformed_token()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Postgres", _connectionString);
            builder.UseSetting("Firebase:ProjectId", "cimmple-upi-monitor");
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-firebase-token");

        var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }
}

public sealed class AuthenticatedApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public AuthenticatedApiFactory(string connectionString)
    {
        _connectionString = connectionString;
        Tokens = new FakeFirebaseTokenStore();
    }

    public FakeFirebaseTokenStore Tokens { get; }

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Postgres", _connectionString);
        builder.UseSetting("Firebase:ProjectId", "cimmple-upi-monitor");
        builder.UseSetting("PublicUrls:PwaBaseUrl", "https://app.payping.cimmple.com");
        builder.UseSetting("TokenEncryption:MasterKey", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("TokenEncryption:KeyVersion", "v1");
        builder.ConfigureServices(services =>
        {
            var existing = services.Where(descriptor => descriptor.ServiceType == typeof(IFirebaseIdTokenVerifier)).ToList();
            foreach (var descriptor in existing)
            {
                services.Remove(descriptor);
            }

            services.AddSingleton<IFirebaseIdTokenVerifier>(Tokens.Verifier);
            var sessionRevokers = services.Where(descriptor => descriptor.ServiceType == typeof(IFirebaseSessionRevoker)).ToList();
            foreach (var descriptor in sessionRevokers)
            {
                services.Remove(descriptor);
            }

            services.AddSingleton<IFirebaseSessionRevoker>(new FakeFirebaseSessionRevoker());
        });
    }
}

public sealed class FakeFirebaseTokenStore
{
    public FakeFirebaseIdTokenVerifier Verifier { get; } = new();
}

public sealed class FakeFirebaseIdTokenVerifier : IFirebaseIdTokenVerifier
{
    private readonly Dictionary<string, FirebaseIdentity> _tokens = new(StringComparer.Ordinal);

    public void Add(string token, FirebaseIdentity identity)
    {
        _tokens[token] = identity;
    }

    public Task<FirebaseIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken)
    {
        return Task.FromResult(_tokens.TryGetValue(idToken, out var identity) ? identity : null);
    }
}

internal sealed record CurrentUserPayload(
    Guid Id,
    string? Email,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
