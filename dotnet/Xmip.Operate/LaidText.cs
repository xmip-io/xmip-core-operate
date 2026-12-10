using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>
/// One buffer a marshaller lays a structure out in: the structure and its
/// arrays first, then the UTF-8 of every text it borrows, each text a borrow
/// of its own span. The buffer is the stack the generator gives the call, or
/// memory of its own where that is too small, freed when the call returns;
/// either outlasts the call (<see cref="EventFilterMarshaller"/>,
/// <see cref="EventRecordMarshaller"/>).
/// </summary>
internal ref struct LaidText
{
    private readonly byte* _start;
    private int _at;

    /// <summary>Lays out from <paramref name="start"/>, the text from
    /// <paramref name="head"/> bytes in, where the structure and its arrays
    /// end.</summary>
    private LaidText(byte* start, int head)
    {
        _start = start;
        _at = head;
    }

    /// <summary>The bytes <paramref name="texts"/> take as UTF-8.</summary>
    internal static int Bytes(params ReadOnlySpan<string> texts)
    {
        int bytes = 0;

        foreach (string text in texts)
        {
            bytes += Encoding.UTF8.GetByteCount(text);
        }

        return bytes;
    }

    /// <summary>Room for <paramref name="total"/> bytes: in
    /// <paramref name="buffer"/> where they fit, else allocated into
    /// <paramref name="allocated"/>, which the marshaller frees.</summary>
    internal static LaidText In(Span<byte> buffer, int total, int head, out byte* allocated)
    {
        unsafe
        {
            allocated = total > buffer.Length ? (byte*)NativeMemory.Alloc((nuint)total) : null;

            byte* start = allocated is null
                ? (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(buffer))
                : allocated;

            return new LaidText(start, head);
        }
    }

    /// <summary>Where the structure, or an array after it, starts.</summary>
    internal readonly T* At<T>(int offset)
        where T : unmanaged
    {
        unsafe
        {
            return (T*)(_start + offset);
        }
    }

    /// <summary><paramref name="text"/> laid after what was laid before, and
    /// the borrow of it; the empty borrow for empty text.</summary>
    internal XmipStr Lay(string text)
    {
        unsafe
        {
            int written = Encoding.UTF8.GetBytes(
                text, new Span<byte>(_start + _at, Encoding.UTF8.GetByteCount(text)));
            XmipStr laid = written == 0 ? default : new XmipStr(_start + _at, (nuint)written);

            _at += written;
            return laid;
        }
    }
}
