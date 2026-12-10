using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// A curve the runtime read and holds (section 8, <c>XmipCurve</c>), freed
/// when it is disposed or collected: a read copies its points out, then
/// disposes it.
/// </summary>
internal sealed class CurveHandle : SafeHandle
{
    /// <summary>None yet: the declaration that reads one sets it.</summary>
    public CurveHandle()
        : base(0, ownsHandle: true)
    {
    }

    /// <summary>Whether it holds no curve.</summary>
    public override bool IsInvalid => handle == 0;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        unsafe
        {
            RuntimeExports.CurveFree(handle);
        }

        return true;
    }
}
