using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using UpiMonitor.Application.Auth;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class NotificationPreferenceTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Preferences_require_authentication()
    {
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/notification-preferences");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Preferences_default_to_enabled_and_can_be_updated()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "prefs-token", firebaseUid);
        await client.GetAsync("/api/v1/me");

        var initialResponse = await client.GetAsync("/api/v1/notification-preferences");
        var initial = await initialResponse.Content.ReadFromJsonAsync<NotificationPreferencePayload>();
        Assert.Equal(HttpStatusCode.OK, initialResponse.StatusCode);
        Assert.True(initial?.NotifyCredits);
        Assert.True(initial?.NotifyDebits);
        Assert.True(initial?.NotifyStatusUpdates);

        var updatedResponse = await client.PutAsJsonAsync(
            "/api/v1/notification-preferences",
            new { notifyCredits = false, notifyDebits = true, notifyStatusUpdates = false });
        var updated = await updatedResponse.Content.ReadFromJsonAsync<NotificationPreferencePayload>();

        Assert.Equal(HttpStatusCode.OK, updatedResponse.StatusCode);
        Assert.False(updated?.NotifyCredits);
        Assert.True(updated?.NotifyDebits);
        Assert.False(updated?.NotifyStatusUpdates);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var stored = await dbContext.NotificationPreferences.SingleAsync(entity => entity.UserId == user.Id);
        Assert.False(stored.NotifyCredits);
        Assert.True(stored.NotifyDebits);
        Assert.False(stored.NotifyStatusUpdates);
        Assert.Equal(UserStatus.Active, user.Status);
    }

    private static HttpClient CreateAuthenticatedClient(AuthenticatedApiFactory factory, string token, string firebaseUid)
    {
        factory.Tokens.Verifier.Add(token, new FirebaseIdentity(firebaseUid, $"{firebaseUid}@example.com"));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }
}

internal sealed record NotificationPreferencePayload(
    bool NotifyCredits,
    bool NotifyDebits,
    bool NotifyStatusUpdates);
