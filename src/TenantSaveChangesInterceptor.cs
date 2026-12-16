using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Trysac.EfcoreTenantIsolation;

/// <summary>
/// A SaveChanges interceptor that stamps the active tenant on inserted rows and rejects
/// cross-tenant inserts, updates and deletes.
/// </summary>
public sealed class TenantSaveChangesInterceptor : SaveChangesInterceptor
{
    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        StampAndValidate(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        StampAndValidate(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void StampAndValidate(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var current = AmbientTenant.CurrentTenantId;
        foreach (var entry in context.ChangeTracker.Entries<ITenantOwned>())
        {
            var owned = entry.Entity;
            switch (entry.State)
            {
                case EntityState.Added:
                    if (string.IsNullOrEmpty(owned.TenantId))
                    {
                        if (current is null)
                        {
                            throw new TenantIsolationException("inserting a tenant-owned row without an active tenant");
                        }

                        owned.TenantId = current;
                    }
                    else if (current is null || !string.Equals(owned.TenantId, current, StringComparison.Ordinal))
                    {
                        throw new TenantIsolationException("inserting a row that belongs to another tenant");
                    }

                    break;
                case EntityState.Modified:
                case EntityState.Deleted:
                    if (current is null)
                    {
                        throw new TenantIsolationException(
                            $"a {entry.State.ToString().ToLowerInvariant()} without an active tenant was rejected");
                    }

                    var original = entry.Property(nameof(ITenantOwned.TenantId)).OriginalValue as string;
                    if (!string.Equals(original, current, StringComparison.Ordinal))
                    {
                        throw new TenantIsolationException("cross-tenant update or delete was rejected");
                    }

                    if (!string.Equals(owned.TenantId, original, StringComparison.Ordinal))
                    {
                        throw new TenantIsolationException("changing the tenant of an existing row was rejected");
                    }

                    break;
                default:
                    break;
            }
        }
    }
}
