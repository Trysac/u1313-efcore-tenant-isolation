namespace Trysac.EfcoreTenantIsolation;

/// <summary>The error raised when a change or a command would break tenant isolation.</summary>
public class TenantIsolationException : Exception
{
    /// <summary>The stable machine-readable code of every instance of this error.</summary>
    public const string ErrorCode = "tenant_isolation";

    /// <summary>Initializes the error with the default message.</summary>
    public TenantIsolationException()
        : base("tenant isolation was violated")
    {
    }

    /// <summary>Initializes the error with a custom message.</summary>
    /// <param name="message">The error message.</param>
    public TenantIsolationException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes the error with a custom message and an inner cause.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The cause of the error.</param>
    public TenantIsolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Gets the stable machine-readable code of this error.</summary>
    public static string Code => ErrorCode;
}
