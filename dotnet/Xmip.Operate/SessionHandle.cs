using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// A browser's session the runtime holds (section 21, <c>XmipSession</c>):
/// every call holds it while it crosses, so a disposed owner frees it when
/// the last call returns, never beneath one.
/// </summary>
internal sealed class SessionHandle : SafeHandle
{
    /// <summary>None yet: the declaration that opens one sets it.</summary>
    public SessionHandle()
        : base(0, ownsHandle: true)
    {
    }

    /// <summary>Whether it holds no session.</summary>
    public override bool IsInvalid => handle == 0;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        unsafe
        {
            RuntimeExports.SessionFree(handle);
        }

        return true;
    }
}
