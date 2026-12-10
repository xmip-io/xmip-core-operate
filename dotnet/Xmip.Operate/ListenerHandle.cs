using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// A web host's listener the runtime holds (section 21, <c>XmipListener</c>):
/// every call holds it while it crosses, so a disposed owner frees it when
/// the last call returns, never beneath one.
/// </summary>
internal sealed class ListenerHandle : SafeHandle
{
    /// <summary>None yet: the declaration that opens one sets it.</summary>
    public ListenerHandle()
        : base(0, ownsHandle: true)
    {
    }

    /// <summary>Whether it holds no listener.</summary>
    public override bool IsInvalid => handle == 0;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        unsafe
        {
            RuntimeExports.ListenerFree(handle);
        }

        return true;
    }
}
