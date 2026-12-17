using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace Trysac.EfcoreTenantIsolation.Tests;

/// <summary>Tests of the tenant isolation pipeline on SQLite.</summary>
public sealed class TenantIsolationTests
{
    private const string TenantA = "tenant-alpha";
    private const string TenantB = "tenant-beta";

    private static ShopContext CreateContext(TenantIsolationOptions? options = null)
    {
        var context = new ShopContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private static void SeedOrder(ShopContext context, string tenant, string note)
    {
        using var scope = AmbientTenant.BeginScope(tenant);
        context.Add(new Order { Note = note });
        context.SaveChanges();
    }

    [Fact]
    public void QueryFilterHidesOtherTenants()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        SeedOrder(context, TenantB, "b");
        using (var scopeA = AmbientTenant.BeginScope(TenantA))
        {
            var order = Assert.Single(context.Orders.ToList());
            Assert.Equal(TenantA, order.TenantId);
        }

        using (var scopeB = AmbientTenant.BeginScope(TenantB))
        {
            var order = Assert.Single(context.Orders.ToList());
            Assert.Equal(TenantB, order.TenantId);
        }
    }

    [Fact]
    public void SharedTablesAreNotFiltered()
    {
        using var context = CreateContext();
        using (var scopeA = AmbientTenant.BeginScope(TenantA))
        {
            context.Add(new GlobalSetting { Value = "shared" });
            context.SaveChanges();
        }

        using (var scopeB = AmbientTenant.BeginScope(TenantB))
        {
            Assert.Single(context.GlobalSettings.ToList());
        }
    }

    [Fact]
    public void IncludesDoNotLeak()
    {
        using var context = CreateContext();
        using (var scopeA = AmbientTenant.BeginScope(TenantA))
        {
            context.Add(new Order
            {
                Note = "a",
                Lines = [new OrderLine { Sku = "a1" }, new OrderLine { Sku = "a2" }],
            });
            context.SaveChanges();
        }

        using (var scopeB = AmbientTenant.BeginScope(TenantB))
        {
            context.Add(new Order { Note = "b", Lines = [new OrderLine { Sku = "b1" }] });
            context.SaveChanges();
        }

        using (var scopeA = AmbientTenant.BeginScope(TenantA))
        {
            var order = Assert.Single(context.Orders.Include(o => o.Lines).ToList());
            Assert.Equal(2, order.Lines.Count);
            Assert.All(order.Lines, line => Assert.Equal(TenantA, line.TenantId));
        }
    }

    [Fact]
    public void ProjectionsDoNotLeak()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        SeedOrder(context, TenantB, "b");
        using var scope = AmbientTenant.BeginScope(TenantA);
        var ids = context.Orders.Select(o => o.TenantId).ToList();
        var id = Assert.Single(ids);
        Assert.Equal(TenantA, id);
    }

    [Fact]
    public void StampsTenantOnInsert()
    {
        using var context = CreateContext();
        using var scope = AmbientTenant.BeginScope(TenantA);
        context.Add(new Order { Note = "a" });
        context.SaveChanges();
        Assert.Equal(TenantA, context.Orders.Single().TenantId);
    }

    [Fact]
    public async Task StampsTenantOnInsertAsync()
    {
        using var context = CreateContext();
        using var scope = AmbientTenant.BeginScope(TenantA);
        context.Add(new Order { Note = "a" });
        await context.SaveChangesAsync();
        Assert.Equal(TenantA, context.Orders.Single().TenantId);
    }

    [Fact]
    public void RejectsCrossTenantInsert()
    {
        using var context = CreateContext();
        using var scope = AmbientTenant.BeginScope(TenantA);
        context.Add(new Order { TenantId = TenantB, Note = "hijack" });
        Assert.Throws<TenantIsolationException>(() => context.SaveChanges());
    }

    [Fact]
    public void RejectsInsertWithForeignTenantWithoutScope()
    {
        using var context = CreateContext();
        context.Add(new Order { TenantId = TenantA, Note = "x" });
        Assert.Throws<TenantIsolationException>(() => context.SaveChanges());
    }

    [Fact]
    public void RejectsInsertWithoutActiveTenant()
    {
        using var context = CreateContext();
        context.Add(new Order { Note = "x" });
        Assert.Throws<TenantIsolationException>(() => context.SaveChanges());
    }

    [Fact]
    public void RejectsCrossTenantUpdate()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantB, "b");
        Order order;
        using (var scopeB = AmbientTenant.BeginScope(TenantB))
        {
            order = context.Orders.Single();
        }

        using (var scopeA = AmbientTenant.BeginScope(TenantA))
        {
            order.Note = "hijack";
            Assert.Throws<TenantIsolationException>(() => context.SaveChanges());
        }
    }

    [Fact]
    public void RejectsCrossTenantDelete()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantB, "b");
        Order order;
        using (var scopeB = AmbientTenant.BeginScope(TenantB))
        {
            order = context.Orders.Single();
        }

        using (var scopeA = AmbientTenant.BeginScope(TenantA))
        {
            context.Remove(order);
            Assert.Throws<TenantIsolationException>(() => context.SaveChanges());
        }
    }

    [Fact]
    public void RejectsTenantReassignment()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantB, "b");
        Order order;
        using (var scopeB = AmbientTenant.BeginScope(TenantB))
        {
            order = context.Orders.Single();
        }

        using (var scopeA = AmbientTenant.BeginScope(TenantA))
        {
            order.TenantId = TenantA;
            Assert.Throws<TenantIsolationException>(() => context.SaveChanges());
        }
    }

    [Fact]
    public void RejectsChangeWithoutActiveTenant()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantB, "b");
        Order order;
        using (var scopeB = AmbientTenant.BeginScope(TenantB))
        {
            order = context.Orders.Single();
        }

        order.Note = "changed";
        Assert.Throws<TenantIsolationException>(() => context.SaveChanges());
    }

    [Fact]
    public void RejectsRawSqlWithoutTenantColumn()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        Assert.Throws<TenantIsolationException>(
            () => context.Database.ExecuteSqlRaw("SELECT * FROM \"Orders\""));
    }

    [Fact]
    public async Task RejectsRawSqlWithoutTenantColumnAsync()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        await Assert.ThrowsAsync<TenantIsolationException>(
            () => context.Database.ExecuteSqlRawAsync("SELECT * FROM \"OrderLines\""));
    }

    [Fact]
    public void AllowsRawSqlWithTenantColumn()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        using var scope = AmbientTenant.BeginScope(TenantA);
        context.Database.ExecuteSqlRaw(
            "SELECT * FROM \"Orders\" WHERE \"TenantId\" = @tenant",
            new SqliteParameter("tenant", TenantA));
    }

    [Fact]
    public void AllowsRawSqlWithTenantParameter()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        using var scope = AmbientTenant.BeginScope(TenantA);
        context.Database.ExecuteSqlRaw(
            "SELECT * FROM \"Orders\" WHERE \"Note\" = @tenant",
            new SqliteParameter("tenant", TenantA));
    }

    [Fact]
    public void RejectsRawSqlWithTenantColumnButNoTenantParameter()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        using var scope = AmbientTenant.BeginScope(TenantA);
        Assert.Throws<TenantIsolationException>(
            () => context.Database.ExecuteSqlRaw("SELECT * FROM \"Orders\" WHERE \"TenantId\" IS NOT NULL"));
    }

    [Fact]
    public void RejectsRawSqlWithTenantColumnOnlyInAComment()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        using var scope = AmbientTenant.BeginScope(TenantA);
        Assert.Throws<TenantIsolationException>(
            () => context.Database.ExecuteSqlRaw("SELECT * FROM \"Orders\" -- \"TenantId\""));
    }

    [Fact]
    public void RejectsRawSqlWithForeignTenantParameter()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        using var scope = AmbientTenant.BeginScope(TenantA);
        Assert.Throws<TenantIsolationException>(
            () => context.Database.ExecuteSqlRaw(
                "SELECT * FROM \"Orders\" WHERE \"Note\" = @tenant",
                new SqliteParameter("tenant", TenantB)));
    }

    [Fact]
    public void AllowsRawSqlOnSharedTables()
    {
        using var context = CreateContext();
        using var scope = AmbientTenant.BeginScope(TenantA);
        context.Database.ExecuteSqlRaw("SELECT * FROM \"GlobalSettings\"");
    }

    [Fact]
    public void RawSqlCheckCanBeDisabled()
    {
        using var context = CreateContext(new TenantIsolationOptions { RequireTenantColumnInRawSql = false });
        SeedOrder(context, TenantA, "a");
        context.Database.ExecuteSqlRaw("SELECT * FROM \"Orders\"");
    }

    [Fact]
    public void ScalarQueriesAreNotRejected()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        SeedOrder(context, TenantB, "b");
        using var scope = AmbientTenant.BeginScope(TenantA);
        Assert.Equal(1, context.Orders.Count());
    }

    [Fact]
    public async Task ScalarQueriesAsyncAreNotRejected()
    {
        using var context = CreateContext();
        SeedOrder(context, TenantA, "a");
        SeedOrder(context, TenantB, "b");
        using var scope = AmbientTenant.BeginScope(TenantA);
        Assert.Equal(1, await context.Orders.CountAsync());
    }

    [Fact]
    public async Task LeakSuitePassesOnSqlite()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using (var setup = new ShopContext(connection))
        {
            setup.Database.EnsureCreated();
        }

        var suite = new TenantLeakSuite(_ => new ShopContext(connection), ShopSeed.SeedAsync);
        var report = await suite.RunAsync();
        Assert.True(report.Passed, string.Join("; ", report.Failures));
    }

    [Fact]
    public async Task LeakSuiteDetectsMissingFilters()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using (var setup = new UnfilteredShopContext(connection))
        {
            setup.Database.EnsureCreated();
        }

        var suite = new TenantLeakSuite(_ => new UnfilteredShopContext(connection), ShopSeed.SeedAsync);
        var report = await suite.RunAsync();
        Assert.False(report.Passed);
        Assert.NotEmpty(report.Failures);
    }

    [Fact]
    public void LeakSuiteRejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new TenantLeakSuite(null!, (_, _) => Task.CompletedTask));
        Assert.Throws<ArgumentNullException>(() => new TenantLeakSuite(_ => CreateContext(), null!));
    }

    [Fact]
    public void ReportPassesWithoutFailures()
    {
        var report = new TenantLeakReport(Array.Empty<string>());
        Assert.True(report.Passed);
        Assert.Empty(report.Failures);
    }

    [Fact]
    public void AmbientTenantScopesNestAndRestore()
    {
        Assert.Null(AmbientTenant.CurrentTenantId);
        using (var outer = AmbientTenant.BeginScope("outer"))
        {
            Assert.Equal("outer", AmbientTenant.CurrentTenantId);
            using (var inner = AmbientTenant.BeginScope("inner"))
            {
                Assert.Equal("inner", AmbientTenant.CurrentTenantId);
            }

            Assert.Equal("outer", AmbientTenant.CurrentTenantId);
        }

        Assert.Null(AmbientTenant.CurrentTenantId);
    }

    [Fact]
    public void AmbientTenantRequiresActiveTenant()
    {
        var error = Assert.Throws<TenantIsolationException>(AmbientTenant.RequireCurrentTenantId);
        Assert.Equal("no tenant is active in the current scope", error.Message);
    }

    [Fact]
    public void AmbientTenantRejectsInvalidIds()
    {
        Assert.Throws<ArgumentNullException>(() => AmbientTenant.BeginScope(null!));
        Assert.Throws<TenantIsolationException>(() => AmbientTenant.BeginScope(string.Empty));
        Assert.Throws<TenantIsolationException>(
            () => AmbientTenant.BeginScope(new string('x', AmbientTenant.MaxTenantIdLength + 1)));
    }

    [Fact]
    public void ExceptionCarriesStableCode()
    {
        Assert.Equal("tenant_isolation", TenantIsolationException.ErrorCode);
        Assert.Equal("tenant_isolation", TenantIsolationException.Code);
        Assert.Equal("tenant isolation was violated", new TenantIsolationException().Message);
        var cause = new InvalidOperationException("cause");
        var wrapped = new TenantIsolationException("custom", cause);
        Assert.Equal("custom", wrapped.Message);
        Assert.Same(cause, wrapped.InnerException);
    }

    [Fact]
    public void CommandInterceptorRejectsNulls()
    {
        Assert.Throws<ArgumentNullException>(() => new TenantCommandInterceptor((IModel)null!));
        Assert.Throws<ArgumentNullException>(() => new TenantCommandInterceptor((DbContext)null!));
    }

    [Fact]
    public void CommandInterceptorAcceptsAModel()
    {
        using var context = CreateContext();
        var interceptor = new TenantCommandInterceptor(context.Model);
        Assert.NotNull(interceptor);
    }

    [Fact]
    public void ModelBuilderRejectsHiddenTenantProperty()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var context = new BrokenContext(connection);
        Assert.Throws<TenantIsolationException>(() => context.Database.EnsureCreated());
    }

    [Fact]
    public void ModelBuilderRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => TenantModelBuilderExtensions.ApplyTenantIsolation(null!));
    }

    [Fact]
    public void OptionsHaveSafeDefaults()
    {
        var options = new TenantIsolationOptions();
        Assert.True(options.RequireTenantColumnInRawSql);
        Assert.Equal("TenantId", TenantIsolationOptions.TenantColumnName);
    }
}
