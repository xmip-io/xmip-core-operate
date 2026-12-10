using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// A publication's scope tree the runtime holds (section 28.1,
/// <c>XmipScopeIndex</c>): immutable, asked from any thread, and released
/// once nothing holds it — an index is shared by every view of one
/// publication and never disposed by any of them, so the collector frees it.
/// </summary>
public sealed class ScopeIndexHandle : SafeHandle
{
    /// <summary>None yet: the call that builds one sets it.</summary>
    public ScopeIndexHandle()
        : base(0, ownsHandle: true)
    {
    }

    // An index another section handed over (section 28.2's surfaces).
    internal ScopeIndexHandle(nint index)
        : this()
    {
        SetHandle(index);
    }

    /// <summary>Whether it holds no index.</summary>
    public override bool IsInvalid => handle == 0;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        unsafe
        {
            RuntimeExports.ScopeIndexFree(handle);
        }

        return true;
    }
}
