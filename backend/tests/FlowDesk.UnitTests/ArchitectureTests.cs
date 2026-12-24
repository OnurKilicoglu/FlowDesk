using System.Reflection;
using FlowDesk.Application.Common;
using FlowDesk.Domain.Common;
using FlowDesk.Infrastructure.Persistence;

namespace FlowDesk.UnitTests;

/// <summary>Dependencies point inward: Infrastructure to Application to Domain, never back.</summary>
public sealed class ArchitectureTests
{
    private static string[] References(Assembly assembly) =>
        [.. assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(n => !n.StartsWith("System", StringComparison.Ordinal))];

    [Fact]
    public void Domain_depends_on_nothing_but_the_runtime() => Assert.Empty(References(typeof(Entity).Assembly));

    [Fact]
    public void Application_knows_neither_the_web_nor_a_database_product()
    {
        var references = References(typeof(IAppDbContext).Assembly);

        Assert.Contains("FlowDesk.Domain", references);
        Assert.DoesNotContain(references, r => r.StartsWith("Npgsql", StringComparison.Ordinal)
            || r.StartsWith("StackExchange", StringComparison.Ordinal) || r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
            || r is "FlowDesk.Infrastructure" or "FlowDesk.API");
        Assert.DoesNotContain("FlowDesk.API", References(typeof(AppDbContext).Assembly));
    }
}
