using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreTenantIsolation;

/// <summary>Model builder extensions that install tenant global query filters.</summary>
public static class TenantModelBuilderExtensions
{
    private static readonly MethodInfo BuildFilterMethod = typeof(TenantModelBuilderExtensions)
        .GetMethod(nameof(BuildFilter), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>
    /// Applies a global query filter and a tenant index on every entity that implements
    /// <see cref="ITenantOwned"/>. The filter reads <see cref="AmbientTenant.CurrentTenantId"/> at execution
    /// time and matches no row while no tenant is active.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <returns>The same model builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    /// <exception cref="TenantIsolationException">
    /// An entity implements <see cref="ITenantOwned"/> but does not expose a public <c>TenantId</c> property.
    /// </exception>
    public static ModelBuilder ApplyTenantIsolation(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            if (entityType.ClrType.GetProperty(nameof(ITenantOwned.TenantId)) is null)
            {
                throw new TenantIsolationException(
                    $"entity {entityType.ClrType.Name} implements ITenantOwned but does not expose a public TenantId property");
            }

            var filter = (LambdaExpression)BuildFilterMethod
                .MakeGenericMethod(entityType.ClrType)
                .Invoke(null, null)!;
            var builder = modelBuilder.Entity(entityType.ClrType);
            builder.HasQueryFilter(filter);
            builder.HasIndex(nameof(ITenantOwned.TenantId));
        }

        return modelBuilder;
    }

    /// <summary>
    /// Builds the filter so that it reaches the tenant through a <see cref="DbContext"/>-typed member. EF Core
    /// only re-evaluates filter values rooted at the context on every execution; any other captured value is
    /// evaluated once and baked into the cached query plan, which would pin the first tenant seen.
    /// </summary>
    /// <typeparam name="TEntity">The tenant-owned entity type.</typeparam>
    /// <returns>The filter expression for the entity type.</returns>
    private static Expression<Func<TEntity, bool>> BuildFilter<TEntity>()
        where TEntity : class, ITenantOwned
    {
        var root = new ContextRoot();
        return entity => entity.TenantId == TenantOf(root.Context);
    }

    /// <summary>Reads the ambient tenant; the context argument only ties the call to the executing context.</summary>
    /// <param name="context">The executing context, supplied by EF Core.</param>
    /// <returns>The tenant identifier active in the current asynchronous flow.</returns>
    private static string? TenantOf(DbContext context)
    {
        _ = context;
        return AmbientTenant.CurrentTenantId;
    }

    /// <summary>Holds a context-typed member that EF Core replaces with the executing context.</summary>
    private sealed class ContextRoot
    {
        /// <summary>Gets the placeholder context; EF Core substitutes the executing context.</summary>
        public DbContext Context { get; } = null!;
    }
}
