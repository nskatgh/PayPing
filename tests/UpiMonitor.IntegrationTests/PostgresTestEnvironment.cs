namespace UpiMonitor.IntegrationTests;

internal static class PostgresTestEnvironment
{
    public static string RequireConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "Set ConnectionStrings__Postgres before running readiness integration tests.");
        return connectionString!;
    }
}
