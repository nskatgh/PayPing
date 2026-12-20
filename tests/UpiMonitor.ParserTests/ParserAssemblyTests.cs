using UpiMonitor.Parsers;

namespace UpiMonitor.ParserTests;

public sealed class ParserAssemblyTests
{
    [Fact]
    public void Parser_assembly_is_loadable_and_isolated()
    {
        var assembly = typeof(ParserAssembly).Assembly;
        var references = assembly.GetReferencedAssemblies().Select(name => name.Name).ToHashSet(StringComparer.Ordinal);
        var project = File.ReadAllText(FindParserProject());

        Assert.Equal("UpiMonitor.Parsers", assembly.GetName().Name);
        Assert.Contains("UpiMonitor.Domain.csproj", project, StringComparison.Ordinal);
        Assert.DoesNotContain("UpiMonitor.Infrastructure", references);
        Assert.DoesNotContain("UpiMonitor.Infrastructure", project, StringComparison.Ordinal);
    }

    private static string FindParserProject()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "UpiMonitor.Parsers", "UpiMonitor.Parsers.csproj");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate UpiMonitor.Parsers.csproj from the test output directory.");
    }
}
