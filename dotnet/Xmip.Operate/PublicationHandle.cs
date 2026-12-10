using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// A publication the runtime read and holds (section 8,
/// <c>XmipPublication</c>), freed when it is disposed or collected: a read
/// copies everything out of it, then disposes it.
/// </summary>
internal sealed class PublicationHandle : SafeHandle
{
    /// <summary>None yet: the declaration that reads one sets it.</summary>
    public PublicationHandle()
        : base(0, ownsHandle: true)
    {
    }

    /// <summary>A publication another section handed over (section
    /// 28.2), freed by this from now on.</summary>
    internal PublicationHandle(nint publication)
        : this()
    {
        SetHandle(publication);
    }

    /// <summary>Whether it holds no publication.</summary>
    public override bool IsInvalid => handle == 0;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        unsafe
        {
            RuntimeExports.PublicationFree(handle);
        }

        return true;
    }
}
