using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.UnitTests.Architecture;

public sealed class DependencyRuleTests
{
    [Fact]
    public void Domain_does_not_reference_other_solution_projects()
    {
        var project = ReadProject("src", "UpiMonitor.Domain", "UpiMonitor.Domain.csproj");

        Assert.DoesNotContain("UpiMonitor.Infrastructure", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Application", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Api", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Worker", project, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", project, StringComparison.Ordinal);
        Assert.DoesNotContain("Npgsql", project, StringComparison.Ordinal);
    }

    [Fact]
    public void Application_references_domain_only()
    {
        var project = ReadProject("src", "UpiMonitor.Application", "UpiMonitor.Application.csproj");

        Assert.Contains("UpiMonitor.Domain.csproj", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Infrastructure", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Api", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Worker", project, StringComparison.Ordinal);
    }

    [Fact]
    public void Parsers_reference_domain_and_do_not_write_to_infrastructure()
    {
        var project = ReadProject("src", "UpiMonitor.Parsers", "UpiMonitor.Parsers.csproj");

        Assert.Contains("UpiMonitor.Domain.csproj", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Infrastructure", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Application", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Api", project, StringComparison.Ordinal);
    }

    [Fact]
    public void Infrastructure_owns_persistence()
    {
        Assert.Equal("UpiMonitor.Infrastructure", typeof(AppDbContext).Assembly.GetName().Name);
    }

    private static string ReadProject(params string[] relativeParts)
    {
        var path = Path.GetFullPath(Path.Combine(GetRepoRoot(), Path.Combine(relativeParts)));
        return File.ReadAllText(path);
    }

    private static string GetRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UpiMonitor.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate UpiMonitor.sln from the test output directory.");
    }
}
