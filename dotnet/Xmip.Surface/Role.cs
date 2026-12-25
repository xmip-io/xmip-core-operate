namespace Xmip.Surface;

/// <summary>Effective rights in one scope, in the runtime's wire order.</summary>
public enum Role
{
    /// <summary>No directory grant.</summary>
    None = -1,
    /// <summary>Observe only.</summary>
    Observer = 0,
    /// <summary>Also operate.</summary>
    Operator = 1,
    /// <summary>Also change configuration and binaries.</summary>
    Developer = 2,
    /// <summary>Also administer access and replace Secrets.</summary>
    Administrator = 3,
}
