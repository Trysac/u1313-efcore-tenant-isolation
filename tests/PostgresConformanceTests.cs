using Xunit;

namespace Trysac.EfcoreTenantIsolation.Tests;

/// <summary>
/// PostgreSQL conformance run of the tenant leak suite. It runs only in CI when POSTGRES_URL is set
/// and skips with a visible warning otherwise, so the local gates pass offline.
/// </summary>
public sealed class PostgresConformanceTests
{
    /// <summary>The environment variable holding the PostgreSQL connection string.</summary>
    public const string PostgresUrlVariable = "POSTGRES_URL";

    /// <summary>Runs the leak suite against PostgreSQL.</summary>
    [Fact]
    [Trait("Category", "conformance")]
    public async Task LeakSuitePassesOnPostgres()
    {
        var url = Environment.GetEnvironmentVariable(PostgresUrlVariable);
        if (string.IsNullOrWhiteSpace(url))
        {
            Console.WriteLine(
                $"WARNING: {PostgresUrlVariable} is not set; skipping the PostgreSQL leak suite.");
            return;
        }

        await using (var setup = new PostgresShopContext(url))
        {
            await setup.Database.EnsureDeletedAsync();
            await setup.Database.EnsureCreatedAsync();
        }

        var suite = new TenantLeakSuite(_ => new PostgresShopContext(url), ShopSeed.SeedAsync);
        var report = await suite.RunAsync();
        Assert.True(report.Passed, string.Join("; ", report.Failures));
    }
}
