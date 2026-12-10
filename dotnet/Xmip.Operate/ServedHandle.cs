using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// An operate listener the runtime serves (section 17, <c>XmipServed</c>):
/// every post holds it while it crosses, so a <see cref="ServedNode"/>
/// disposed meanwhile stops it when the last post returns, never beneath
/// one.
/// </summary>
internal sealed class ServedHandle : SafeHandle
{
    /// <summary>None yet: the declaration that serves one sets it.</summary>
    public ServedHandle()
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
            RuntimeExports.OperateServeStop(handle);
        }

        return true;
    }
}
