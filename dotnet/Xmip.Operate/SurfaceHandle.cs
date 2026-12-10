namespace Xmip.Operate;

/// <summary>A surface the runtime opened (section 28.2,
/// <c>XmipSurface</c>), freed as <see cref="KeptHandle"/> says, its follow
/// ending with it.</summary>
internal sealed class SurfaceHandle : KeptHandle
{
    /// <summary>None yet: the declaration that opens one sets it.</summary>
    public SurfaceHandle()
    {
    }

    /// <inheritdoc />
    protected override void Free(nint held)
    {
        unsafe
        {
            RuntimeExports.SurfaceFree(held);
        }
    }
}
