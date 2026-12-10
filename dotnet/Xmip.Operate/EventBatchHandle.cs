using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// A batch of Events a drain answered (section 11, <c>XmipEventBatch</c>),
/// freed when it is disposed or collected: a drain copies its Events out,
/// then disposes it.
/// </summary>
internal sealed class EventBatchHandle : SafeHandle
{
    /// <summary>None yet: the declaration that drains one sets it.</summary>
    public EventBatchHandle()
        : base(0, ownsHandle: true)
    {
    }

    /// <summary>Whether it holds no batch.</summary>
    public override bool IsInvalid => handle == 0;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        unsafe
        {
            RuntimeExports.EventBatchFree(handle);
        }

        return true;
    }
}
