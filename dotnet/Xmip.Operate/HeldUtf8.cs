using System.Text;

namespace Xmip.Operate;

/// <summary>
/// The UTF-8 of text a runtime answer borrows from: a scope whose parts, or
/// evidence whose node, the runtime answers as borrows of the bytes it was
/// given. <see cref="Xmip.Abi.Module.XmipStrMarshaller"/> pins bytes for
/// the call only, and these must stay where they are until the answer is
/// read, after it.
/// </summary>
internal static class HeldUtf8
{
    /// <summary>The UTF-8 of <paramref name="text"/>: in
    /// <paramref name="stack"/> when it fits, else in an array of its own on
    /// the pinned heap. Neither moves while the caller's frame holds the
    /// span.</summary>
    internal static ReadOnlySpan<byte> Of(string text, Span<byte> stack)
    {
        ArgumentNullException.ThrowIfNull(text);

        int count = Encoding.UTF8.GetByteCount(text);
        Span<byte> into = stack;

        if (count > stack.Length)
        {
            // Every byte is written by the encoder before anything reads it.
            unsafe
            {
                into = GC.AllocateUninitializedArray<byte>(count, pinned: true);
            }
        }

        return into[..Encoding.UTF8.GetBytes(text, into)];
    }
}
