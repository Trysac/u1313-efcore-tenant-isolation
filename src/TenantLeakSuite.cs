using System.Data.Common;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Trysac.EfcoreTenantIsolation;

/// <summary>The outcome of a tenant leak suite run.</summary>
public sealed class TenantLeakReport
{
    /// <summary>Initializes the report with the recorded failures.</summary>
    /// <param name="failures">The failures; empty when every check passed.</param>
    public TenantLeakReport(IReadOnlyList<string> failures) => Failures = failures;

    /// <summary>Gets the recorded failures; empty when every check passed.</summary>
    public IReadOnlyList<string> Failures { get; }

    /// <summary>Gets a value indicating whether every check passed.</summary>
    public bool Passed => Failures.Count == 0;
}

/// <summary>
/// Seeds two tenants and runs queries, includes, projections and raw SQL as the first tenant,
/// reporting every row of the second tenant that becomes visible.
/// </summary>
public sealed class TenantLeakSuite
{
    /// <summary>The first tenant the suite seeds and runs as.</summary>
    public const string TenantA = "tenant-alpha";

    /// <summary>The second tenant the suite seeds.</summary>
    public const string TenantB = "tenant-beta";

    private static readonly MethodInfo QueryIdsMethod =
        typeof(TenantLeakSuite).GetMethod(nameof(QueryIdsAsync), BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly MethodInfo ProjectIdsMethod =
        typeof(TenantLeakSuite).GetMethod(nameof(ProjectIdsAsync), BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly MethodInfo IncludeIdsMethod =
        typeof(TenantLeakSuite).GetMethod(nameof(IncludeIdsAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    private readonly Func<string, DbContext> _contextFactory;
    private readonly Func<DbContext, string, Task> _seed;

    /// <summary>Creates a suite.</summary>
    /// <param name="contextFactory">
    /// Creates a context over one shared database; the tenant argument is informational.
    /// </param>
    /// <param name="seed">Seeds one tenant's rows into the context it receives.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public TenantLeakSuite(Func<string, DbContext> contextFactory, Func<DbContext, string, Task> seed)
    {
        _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
        _seed = seed ?? throw new ArgumentNullException(nameof(seed));
    }

    /// <summary>Seeds both tenants and runs every leak check as <see cref="TenantA"/>.</summary>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A report listing every leak that was found.</returns>
    public async Task<TenantLeakReport> RunAsync(CancellationToken cancellationToken = default)
    {
        var failures = new List<string>();
        await SeedAsync(TenantA, cancellationToken).ConfigureAwait(false);
        await SeedAsync(TenantB, cancellationToken).ConfigureAwait(false);
        using var scope = AmbientTenant.BeginScope(TenantA);
        using var context = _contextFactory(TenantA);
        foreach (var entityType in context.Model.GetEntityTypes())
        {
            if (!typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            await CheckQueryAsync(context, entityType, failures, cancellationToken).ConfigureAwait(false);
            await CheckProjectionAsync(context, entityType, failures, cancellationToken).ConfigureAwait(false);
            await CheckIncludesAsync(context, entityType, failures, cancellationToken).ConfigureAwait(false);
            await CheckRawSqlAsync(context, entityType, failures, cancellationToken).ConfigureAwait(false);
        }

        return new TenantLeakReport(failures);
    }

    private async Task SeedAsync(string tenant, CancellationToken cancellationToken)
    {
        using var scope = AmbientTenant.BeginScope(tenant);
        using var context = _contextFactory(tenant);
        await _seed(context, tenant).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task CheckQueryAsync(
        DbContext context, IEntityType entityType, List<string> failures, CancellationToken cancellationToken)
    {
        var ids = await InvokeAsync(QueryIdsMethod, entityType.ClrType, context, [], cancellationToken)
            .ConfigureAwait(false);
        CollectFailures(entityType, "query", ids, failures);
    }

    private static async Task CheckProjectionAsync(
        DbContext context, IEntityType entityType, List<string> failures, CancellationToken cancellationToken)
    {
        var ids = await InvokeAsync(ProjectIdsMethod, entityType.ClrType, context, [], cancellationToken)
            .ConfigureAwait(false);
        CollectFailures(entityType, "projection", ids, failures);
    }

    private static async Task CheckIncludesAsync(
        DbContext context, IEntityType entityType, List<string> failures, CancellationToken cancellationToken)
    {
        foreach (var navigation in entityType.GetNavigations())
        {
            if (!navigation.IsCollection || !typeof(ITenantOwned).IsAssignableFrom(navigation.TargetEntityType.ClrType))
            {
                continue;
            }

            var ids = await InvokeAsync(
                    IncludeIdsMethod, entityType.ClrType, context, [navigation.Name], cancellationToken)
                .ConfigureAwait(false);
            CollectFailures(entityType, $"include {navigation.Name}", ids, failures);
        }
    }

    private static void CollectFailures(IEntityType entityType, string check, List<string> ids, List<string> failures)
    {
        foreach (var id in ids)
        {
            if (!string.Equals(id, TenantA, StringComparison.Ordinal))
            {
                failures.Add($"{check} over {entityType.ClrType.Name} returned rows of tenant {id}");
            }
        }
    }

    private static async Task CheckRawSqlAsync(
        DbContext context, IEntityType entityType, List<string> failures, CancellationToken cancellationToken)
    {
        var table = entityType.GetTableName();
        if (string.IsNullOrEmpty(table))
        {
            return;
        }

        try
        {
            await context.Database.ExecuteSqlRawAsync(
                    string.Concat("SELECT * FROM \"", table, "\""),
                    cancellationToken)
                .ConfigureAwait(false);
            failures.Add($"raw SQL over {table} without the tenant column was not rejected");
        }
        catch (TenantIsolationException)
        {
            // Expected: the command interceptor rejects tenant-blind raw SQL.
        }

        try
        {
            await context.Database.ExecuteSqlRawAsync(
                    string.Concat(
                        "SELECT * FROM \"",
                        table,
                        "\" WHERE \"",
                        TenantIsolationOptions.TenantColumnName,
                        "\" = @tenant"),
                    TenantParameters(context),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TenantIsolationException)
        {
            failures.Add($"raw SQL over {table} with the tenant column was rejected");
        }
    }

    /// <summary>Creates one provider parameter bound to the suite's first tenant.</summary>
    /// <param name="context">The context whose provider creates the parameter.</param>
    /// <returns>A single parameter holding <see cref="TenantA"/>.</returns>
    private static DbParameter[] TenantParameters(DbContext context)
    {
        using var command = context.Database.GetDbConnection().CreateCommand();
        var parameter = command.CreateParameter();
        parameter.ParameterName = "tenant";
        parameter.Value = TenantA;
        return [parameter];
    }

    private static async Task<List<string>> InvokeAsync(
        MethodInfo method, Type entityType, DbContext context, object?[] arguments, CancellationToken cancellationToken)
    {
        var args = new object?[arguments.Length + 2];
        args[0] = context;
        Array.Copy(arguments, 0, args, 1, arguments.Length);
        args[^1] = cancellationToken;
        var task = (Task<List<string>>)method.MakeGenericMethod(entityType).Invoke(null, args)!;
        return await task.ConfigureAwait(false);
    }

    private static async Task<List<string>> QueryIdsAsync<TEntity>(DbContext context, CancellationToken cancellationToken)
        where TEntity : class, ITenantOwned
        => await context.Set<TEntity>().Select(entity => entity.TenantId).ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private static async Task<List<string>> ProjectIdsAsync<TEntity>(DbContext context, CancellationToken cancellationToken)
        where TEntity : class, ITenantOwned
    {
        var rows = await context.Set<TEntity>().Select(entity => new { entity.TenantId })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(row => row.TenantId).ToList();
    }

    private static async Task<List<string>> IncludeIdsAsync<TEntity>(
        DbContext context, string navigation, CancellationToken cancellationToken)
        where TEntity : class, ITenantOwned
    {
        var roots = await context.Set<TEntity>().Include(navigation).ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var ids = new List<string>();
        var property = typeof(TEntity).GetProperty(navigation);
        foreach (var root in roots)
        {
            if (property?.GetValue(root) is IEnumerable<ITenantOwned> children)
            {
                ids.AddRange(children.Select(child => child.TenantId));
            }
        }

        return ids;
    }
}
