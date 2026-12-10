using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// The one way a call holds a handle the runtime may be asked to free on
/// another thread: held, it is freed only when the last holder lets go, so
/// nothing crosses after it is freed; closed, the call answers as its owner
/// answers once disposed. The spin waits on a count of calls in flight that
/// each owner kept of its own until 2026-12-09.
/// </summary>
internal static class HandleHold
{
    /// <summary>Holds <paramref name="handle"/>; false where it is closed,
    /// nothing held.</summary>
    internal static bool Enter(SafeHandle handle)
    {
        if (handle.IsClosed)
        {
            return false;
        }

        bool held = false;

        // Closed between the look and the hold: a dispose on another thread
        // won the race, which only the hold can tell.
        try
        {
            handle.DangerousAddRef(ref held);
        }
        catch (ObjectDisposedException)
        {
            return false;
        }

        return held;
    }

    /// <summary>Lets go of a hold <see cref="Enter"/> took.</summary>
    internal static void Exit(SafeHandle handle)
    {
        handle.DangerousRelease();
    }
}
