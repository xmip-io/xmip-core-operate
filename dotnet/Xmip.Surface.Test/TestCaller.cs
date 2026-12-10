using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The caller this test process is to the runtime's gate, the account a test
/// serving a local node lists in a role.
/// </summary>
internal static class TestCaller
{
    /// <summary>This process's caller, proved by the runtime; one it cannot
    /// prove fails the test with the runtime's words.</summary>
    public static HeldCaller Process()
    {
        return RuntimeLibrary.Rules.SecurityRoles.TryProcess(
            out HeldCaller? caller, out string? refusal)
            ? caller
            : throw new InvalidOperationException(refusal);
    }
}
