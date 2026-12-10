namespace Xmip.Operate;

/// <summary>A node reached the runtime holds (section 17,
/// <c>XmipRemote</c>), freed as <see cref="KeptHandle"/> says.</summary>
internal sealed class RemoteHandle : KeptHandle
{
    /// <summary>None yet: the declaration that opens one sets it.</summary>
    public RemoteHandle()
    {
    }

    /// <inheritdoc />
    protected override void Free(nint held)
    {
        unsafe
        {
            RuntimeExports.RemoteFree(held);
        }
    }
}
