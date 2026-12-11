using System.Buffers;
using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>
/// The one way a call whose answer the runtime writes into the caller's
/// buffer is made: section 5's rule for every reading function, "fills up to
/// <c>cap</c> entries, reports the true count in <c>out_len</c> whether or
/// not it fit". The buffer is rented, so a call allocates none of its own;
/// an answer longer than the first room is asked for once more at its true
/// length, and the answer read is never more than the buffer holds.
/// </summary>
/// <remarks>
/// Written once for the 35 buffers, 22 retries and 16 rooms each call kept of
/// its own until 2026-12-09. The state a call needs crosses as an argument,
/// so its lambdas are static and nothing is captured; what the answer is
/// read into is the reader's, and nothing may keep the span.
/// </remarks>
internal static class NativeAnswer
{
    /// <summary>The call: <paramref name="answer"/> to fill, its length the
    /// capacity, and the true length in <paramref name="needed"/>.</summary>
    internal delegate XmipStatus Asking<TState, TItem>(
        TState state, Span<TItem> answer, out nuint needed)
        where TState : allows ref struct
        where TItem : unmanaged;

    /// <summary>The answer read, with the status the call returned.</summary>
    internal delegate TResult Reading<TState, TItem, TResult>(
        TState state, XmipStatus status, ReadOnlySpan<TItem> answer)
        where TState : allows ref struct
        where TItem : unmanaged;

    /// <summary>Asks for UTF-8 into <paramref name="room"/> bytes first, as
    /// <see cref="Ask{TState, TItem, TResult}"/> does.</summary>
    internal static TResult Ask<TState, TResult>(
        TState state,
        int room,
        Asking<TState, byte> ask,
        Reading<TState, byte, TResult> read)
        where TState : allows ref struct
    {
        return Ask<TState, byte, TResult>(state, room, ask, read);
    }

    /// <summary>Asks into <paramref name="room"/> items first, and once more
    /// at the true length when the answer is longer; then reads what was
    /// written.</summary>
    internal static TResult Ask<TState, TItem, TResult>(
        TState state,
        int room,
        Asking<TState, TItem> ask,
        Reading<TState, TItem, TResult> read)
        where TState : allows ref struct
        where TItem : unmanaged
    {
        TItem[] rented = ArrayPool<TItem>.Shared.Rent(room);

        try
        {
            XmipStatus status = ask(state, rented, out nuint needed);

            if (needed > (nuint)rented.Length)
            {
                TItem[] small = rented;
                rented = [];
                ArrayPool<TItem>.Shared.Return(small);
                rented = ArrayPool<TItem>.Shared.Rent(checked((int)needed));
                status = ask(state, rented, out needed);
            }

            int written = (int)Math.Min(needed, (nuint)rented.Length);

            return read(state, status, rented.AsSpan(0, written));
        }
        finally
        {
            if (rented.Length > 0)
            {
                ArrayPool<TItem>.Shared.Return(rented);
            }
        }
    }

    /// <summary>What a refusal of the runtime's says: the words it writes
    /// with every refusal, each kind under its own status (section 3), else
    /// the status where it wrote none.</summary>
    internal static string Refused(XmipStatus status, string said)
    {
        return said.Length > 0 ? said : $"the runtime answered with {status}";
    }
}
