namespace Trysac.EfcoreTenantIsolation;

/// <summary>Options of the tenant isolation interceptors.</summary>
public sealed class TenantIsolationOptions
{
    /// <summary>The tenant column that every tenant-owned entity carries.</summary>
    public const string TenantColumnName = "TenantId";

    /// <summary>
    /// Gets or sets a value indicating whether SQL over tenant tables must carry a parameter bound to
    /// the active tenant. The default is <c>true</c>.
    /// </summary>
    public bool RequireTenantColumnInRawSql { get; set; } = true;
}
