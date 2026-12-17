namespace Trysac.EfcoreTenantIsolation;

/// <summary>Marks an entity whose rows belong to exactly one tenant.</summary>
public interface ITenantOwned
{
    /// <summary>Gets or sets the identifier of the tenant that owns the row.</summary>
    string TenantId { get; set; }
}
