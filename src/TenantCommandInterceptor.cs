using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Trysac.EfcoreTenantIsolation;

/// <summary>
/// A command interceptor that rejects SQL over tenant tables unless the command carries a parameter
/// bound to the active tenant. EF-generated SQL always satisfies the rule: filtered queries carry the
/// filter's tenant parameter and SaveChanges statements carry the tenant value as a parameter. A bare
/// mention of the tenant column (for example <c>WHERE "TenantId" IS NOT NULL</c>), a tenant column name
/// inside a comment or a parameter bound to another tenant are all rejected. The check runs on the
/// <c>ReaderExecuting</c>, <c>ScalarExecuting</c> and <c>NonQueryExecuting</c> interception points, which
/// EF Core raises for every command, raw or generated, before it executes.
/// </summary>
public sealed class TenantCommandInterceptor : DbCommandInterceptor, IDbCommandInterceptor
{
    private readonly IModel? _model;
    private readonly DbContext? _context;
    private readonly TenantIsolationOptions _options;
    private HashSet<string>? _tenantTables;

    /// <summary>Creates the interceptor from an already built model.</summary>
    /// <param name="model">The model to read the tenant table names from.</param>
    /// <param name="options">The options; the defaults apply when null.</param>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    public TenantCommandInterceptor(IModel model, TenantIsolationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _options = options ?? new TenantIsolationOptions();
        _tenantTables = CollectTenantTables(model);
    }

    /// <summary>Creates the interceptor that reads the model from <paramref name="context"/> on first use.</summary>
    /// <param name="context">The context whose model lists the tenant tables.</param>
    /// <param name="options">The options; the defaults apply when null.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is null.</exception>
    public TenantCommandInterceptor(DbContext context, TenantIsolationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _options = options ?? new TenantIsolationOptions();
    }

    private HashSet<string> TenantTablesSet => _tenantTables ??= CollectTenantTables(_model ?? _context!.Model);

    /// <summary>Checks every reader command before it executes.</summary>
    /// <param name="command">The command about to execute.</param>
    /// <param name="eventData">The event data of the command.</param>
    /// <param name="result">The result to pass through.</param>
    /// <returns>The unchanged result.</returns>
    /// <exception cref="TenantIsolationException">
    /// The command is SQL over a tenant table without a parameter bound to the active tenant.
    /// </exception>
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Check(command);
        return result;
    }

    /// <summary>Checks every reader command before it executes.</summary>
    /// <param name="command">The command about to execute.</param>
    /// <param name="eventData">The event data of the command.</param>
    /// <param name="result">The result to pass through.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The unchanged result.</returns>
    /// <exception cref="TenantIsolationException">
    /// The command is SQL over a tenant table without a parameter bound to the active tenant.
    /// </exception>
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Check(command);
        return ValueTask.FromResult(result);
    }

    /// <summary>Checks every scalar command before it executes.</summary>
    /// <param name="command">The command about to execute.</param>
    /// <param name="eventData">The event data of the command.</param>
    /// <param name="result">The result to pass through.</param>
    /// <returns>The unchanged result.</returns>
    /// <exception cref="TenantIsolationException">
    /// The command is SQL over a tenant table without a parameter bound to the active tenant.
    /// </exception>
    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Check(command);
        return result;
    }

    /// <summary>Checks every scalar command before it executes.</summary>
    /// <param name="command">The command about to execute.</param>
    /// <param name="eventData">The event data of the command.</param>
    /// <param name="result">The result to pass through.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The unchanged result.</returns>
    /// <exception cref="TenantIsolationException">
    /// The command is SQL over a tenant table without a parameter bound to the active tenant.
    /// </exception>
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        Check(command);
        return ValueTask.FromResult(result);
    }

    /// <summary>Checks every non-query command before it executes.</summary>
    /// <param name="command">The command about to execute.</param>
    /// <param name="eventData">The event data of the command.</param>
    /// <param name="result">The result to pass through.</param>
    /// <returns>The unchanged result.</returns>
    /// <exception cref="TenantIsolationException">
    /// The command is SQL over a tenant table without a parameter bound to the active tenant.
    /// </exception>
    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        Check(command);
        return result;
    }

    /// <summary>Checks every non-query command before it executes.</summary>
    /// <param name="command">The command about to execute.</param>
    /// <param name="eventData">The event data of the command.</param>
    /// <param name="result">The result to pass through.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The unchanged result.</returns>
    /// <exception cref="TenantIsolationException">
    /// The command is SQL over a tenant table without a parameter bound to the active tenant.
    /// </exception>
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Check(command);
        return ValueTask.FromResult(result);
    }

    private static HashSet<string> CollectTenantTables(IModel model)
    {
        var tables = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entityType in model.GetEntityTypes())
        {
            if (!typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var table = entityType.GetTableName();
            if (!string.IsNullOrEmpty(table))
            {
                tables.Add(table.ToLowerInvariant());
            }
        }

        return tables;
    }

    private void Check(DbCommand command)
    {
        if (!_options.RequireTenantColumnInRawSql)
        {
            return;
        }

        var text = command.CommandText;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var lower = text.ToLowerInvariant();
        if (lower.StartsWith("create", StringComparison.Ordinal)
            || lower.StartsWith("alter", StringComparison.Ordinal)
            || lower.StartsWith("drop", StringComparison.Ordinal))
        {
            // Schema statements (migrations, EnsureCreated) are not tenant-scoped reads or writes.
            return;
        }

        if (!TenantTablesSet.Any(table => lower.Contains(table, StringComparison.Ordinal)))
        {
            return;
        }

        var current = AmbientTenant.RequireCurrentTenantId();
        foreach (DbParameter parameter in command.Parameters)
        {
            if (parameter.Value is string value && string.Equals(value, current, StringComparison.Ordinal))
            {
                return;
            }
        }

        throw new TenantIsolationException(
            "raw SQL over a tenant table without a parameter bound to the active tenant was rejected");
    }
}
