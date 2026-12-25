using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using UpiMonitor.Api;
using UpiMonitor.Infrastructure.Observability;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class ApiHealthEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ApiHealthEndpointTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Live_returns_healthy_without_database()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");
        var payload = await response.Content.ReadFromJsonAsync<HealthPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", payload?.Status);
        Assert.True(response.Headers.Contains(CorrelationIdMiddleware.HeaderName));
    }

    [Fact]
    public async Task Ready_returns_service_unavailable_when_database_is_unreachable()
    {
        using var factory = _factory.WithConnectionString(
            "Host=127.0.0.1;Port=1;Database=upimonitor;Username=upimonitor;Timeout=1;Pooling=false");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");
        var payload = await response.Content.ReadFromJsonAsync<HealthPayload>();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", payload?.Status);
        Assert.Contains(payload?.Checks ?? [], check => check.Name == "postgres" && check.Status == "Unhealthy");
    }

    [Fact]
    public async Task Ready_returns_healthy_when_database_is_available()
    {
        var connectionString = PostgresTestEnvironment.RequireConnectionString();
        using var factory = _factory.WithConnectionString(connectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");
        var payload = await response.Content.ReadFromJsonAsync<HealthPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", payload?.Status);
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details_without_stack_trace()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/does-not-exist");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("stack", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Npgsql", body, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string? _connectionString;

    public ApiFactory()
    {
    }

    private ApiFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    public ApiFactory WithConnectionString(string connectionString) => new(connectionString);

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Postgres", _connectionString ?? string.Empty);
    }
}

internal sealed record HealthPayload(string Status, HealthCheckPayload[] Checks);

internal sealed record HealthCheckPayload(string Name, string Status);
