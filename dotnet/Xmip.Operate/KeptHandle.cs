using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// A handle the runtime holds whose open may have handed it a keeper to sign
/// with — section 17's kept open, section 28.2's kept surface (ADR-0034,
/// amendment 2026-10-15): every call holds it while it crosses, so an owner
/// disposed meanwhile frees it when the last call returns, never beneath one;
/// the keeper is freed after it, as the runtime signs no more once it is
/// freed.
/// </summary>
internal abstract class KeptHandle : SafeHandle
{
    private GCHandle<Func<byte[], byte[]>> _keeper;

    /// <summary>None yet: the declaration that opens one sets it.</summary>
    protected KeptHandle()
        : base(0, ownsHandle: true)
    {
    }

    /// <summary>Whether it holds nothing.</summary>
    public override bool IsInvalid => handle == 0;

    /// <summary>The keeper the runtime calls back while it lives.</summary>
    internal void Keep(GCHandle<Func<byte[], byte[]>> keeper)
    {
        _keeper = keeper;
    }

    /// <inheritdoc />
    protected sealed override bool ReleaseHandle()
    {
        Free(handle);

        if (_keeper.IsAllocated)
        {
            unsafe
            {
                _keeper.Dispose();
            }
        }

        return true;
    }

    /// <summary>The runtime's own free of <paramref name="held"/>.</summary>
    protected abstract void Free(nint held);
}
