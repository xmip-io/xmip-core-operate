using System.Buffers;
using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>
/// The one way a call that acts reads what it said: asked once, never again
/// at a longer length, because asking again would act twice; a longer
/// sentence is cut at the room. <see cref="NativeAnswer"/> is every call
/// asked again at its true length.
/// </summary>
internal static class NativeOnce
{
    /// <summary>The status <paramref name="ask"/> answered, and what it
    /// wrote into <paramref name="room"/> bytes in
    /// <paramref name="said"/>.</summary>
    internal static XmipStatus Ask<TState>(
        TState state, int room, NativeAnswer.Asking<TState, byte> ask, out string said)
        where TState : allows ref struct
    {
        (XmipStatus status, said) = Ask<TState, (XmipStatus, string)>(
            state,
            room,
            ask,
            static (_, status, written) => (status, Encoding.UTF8.GetString(written)));
        return status;
    }

    /// <summary>What <paramref name="read"/> makes of what
    /// <paramref name="ask"/> wrote into <paramref name="room"/> bytes, with
    /// the status it answered.</summary>
    internal static TResult Ask<TState, TResult>(
        TState state,
        int room,
        NativeAnswer.Asking<TState, byte> ask,
        NativeAnswer.Reading<TState, byte, TResult> read)
        where TState : allows ref struct
    {
        byte[] rented = ArrayPool<byte>.Shared.Rent(room);

        try
        {
            XmipStatus status = ask(state, rented, out nuint length);

            return read(
                state, status, rented.AsSpan(0, (int)Math.Min(length, (nuint)rented.Length)));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}
