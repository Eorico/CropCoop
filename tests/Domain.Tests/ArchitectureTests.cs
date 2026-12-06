using System.Reflection;

namespace Domain.Tests;

public class ArchitectureTests
{
    private static readonly string[] ForbiddenPrefixes =
    {
        "Microsoft.AspNetCore", "Microsoft.Extensions", "MongoDB", "MediatR",
        "FluentValidation", "StackExchange.Redis", "Application", "Infrastructure", "API"
    };

    [Fact]
    public void Domain_references_no_framework_driver_or_outer_layer()
    {
        var references = typeof(Common.Entity<>).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToList();

        var offending = references
            .Where(name => ForbiddenPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(offending);
    }
}
