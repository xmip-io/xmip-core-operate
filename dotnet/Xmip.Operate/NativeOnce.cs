using System.Buffers;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// The one way a call that acts reads what it said: asked once, never again
/// at a longer length, because asking again would act twice; a longer
/// answer has an unknown outcome and must never be parsed as complete, and
/// so has a call that panicked, which says nothing of how far it came.
/// Both are read as <see cref="XmipStatus.Truncated"/>.
/// <see cref="NativeAnswer"/> is every call asked again at its true
/// length.
/// </summary>
internal static class NativeOnce
{
    // Allow room for each result sentence and the echoed object identifiers.
    internal static int ActRoom(int baseline, int count, int inputBytes) =>
        checked(baseline + (count * 1024) + inputBytes);

    // What an operator does about an act whose answer was lost: the
    // runtime's phrase, the same for every surface.
    internal static string Uncertain =>
        RuntimeWords.Current?.Phrase(Phrase.UncertainAct)
            ?? $"status {XmipStatus.Truncated:D}";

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

            return length > (nuint)rented.Length
                || status is XmipStatus.Truncated or XmipStatus.Panic
                ? read(
                    state,
                    XmipStatus.Truncated,
                    Encoding.UTF8.GetBytes(Uncertain))
                : read(state, status, rented.AsSpan(0, (int)length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}
