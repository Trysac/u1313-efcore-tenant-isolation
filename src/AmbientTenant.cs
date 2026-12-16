namespace Trysac.EfcoreTenantIsolation;

/// <summary>The ambient tenant identifier that flows with the asynchronous execution context.</summary>
public static class AmbientTenant
{
    /// <summary>The maximum length of a tenant identifier.</summary>
    public const int MaxTenantIdLength = 128;

    private static readonly AsyncLocal<string?> Flow = new();

    /// <summary>Gets the tenant identifier active in the current asynchronous flow, or null when none is active.</summary>
    public static string? CurrentTenantId => Flow.Value;

    /// <summary>Gets the active tenant identifier or throws when no tenant is active.</summary>
    /// <returns>The active tenant identifier.</returns>
    /// <exception cref="TenantIsolationException">No tenant is active in the current scope.</exception>
    public static string RequireCurrentTenantId()
        => Flow.Value ?? throw new TenantIsolationException("no tenant is active in the current scope");

    /// <summary>Sets the ambient tenant to <paramref name="tenantId"/> until the returned scope is disposed.</summary>
    /// <param name="tenantId">The tenant identifier; between 1 and 128 characters.</param>
    /// <returns>A scope that restores the previous tenant when disposed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tenantId"/> is null.</exception>
    /// <exception cref="TenantIsolationException"><paramref name="tenantId"/> is empty or longer than 128 characters.</exception>
    public static IDisposable BeginScope(string tenantId)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        if (tenantId.Length is < 1 or > MaxTenantIdLength)
        {
            throw new TenantIsolationException($"tenant id must be between 1 and {MaxTenantIdLength} characters");
        }

        var scope = new TenantScope();
        Flow.Value = tenantId;
        return scope;
    }

    private sealed class TenantScope : IDisposable
    {
        private readonly string? _previous = Flow.Value;
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Flow.Value = _previous;
        }
    }
}
