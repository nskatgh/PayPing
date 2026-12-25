using Microsoft.EntityFrameworkCore;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

internal static class PostgresTestEnvironment
{
    // EF Core 10 + Npgsql can apply the same pending migration twice when several
    // test classes call MigrateAsync in parallel against one empty database.
    private static readonly SemaphoreSlim MigrationLock = new(1, 1);

    public static string RequireConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "Set ConnectionStrings__Postgres before running readiness integration tests.");
        return connectionString!;
    }

    public static async Task MigrateAsync()
    {
        var connectionString = RequireConnectionString();
        await MigrationLock.WaitAsync();
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connectionString)
                .Options;
            await using var dbContext = new AppDbContext(options);
            await dbContext.Database.MigrateAsync();
        }
        finally
        {
            MigrationLock.Release();
        }
    }
}
