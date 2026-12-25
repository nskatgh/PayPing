using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UpiMonitor.Worker;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class WorkerHealthEndpointTests : IClassFixture<WorkerFactory>
{
    private readonly WorkerFactory _factory;

    public WorkerHealthEndpointTests(WorkerFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Live_returns_healthy()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");
        var payload = await response.Content.ReadFromJsonAsync<HealthPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", payload?.Status);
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
}

public sealed class WorkerFactory : WebApplicationFactory<Program>
{
    private readonly string? _connectionString;

    public WorkerFactory()
    {
    }

    private WorkerFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    public WorkerFactory WithConnectionString(string connectionString) => new(connectionString);

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Postgres", _connectionString ?? string.Empty);
        builder.ConfigureServices(services =>
        {
            var hostedServices = services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService)).ToList();
            foreach (var descriptor in hostedServices)
            {
                services.Remove(descriptor);
            }
        });
    }
}
