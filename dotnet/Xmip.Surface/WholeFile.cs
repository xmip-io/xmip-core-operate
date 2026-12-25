using System.Buffers;
using System.Text;

namespace Xmip.Surface;

/// <summary>
/// A file replaced whole, so a reader never sees half of it: the bytes are
/// written to a temporary file of their own beside it — a name no other
/// writer uses — flushed to the device, then renamed over it. The temporary
/// file is gone afterwards, whether the rename happened or not.
/// </summary>
internal static class WholeFile
{
    /// <summary>Replace <paramref name="path"/> with <paramref name="bytes"/>.</summary>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be written.</exception>
    public static void Replace(string path, ReadOnlySpan<byte> bytes, Func<bool> allowed)
    {
        string temp = $"{path}.{Guid.NewGuid():n}.writing";

        try
        {
            using (FileStream file = new(temp, FileMode.CreateNew, FileAccess.Write))
            {
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }

            if (!allowed())
            {
                throw new UnauthorizedAccessException("Publication grant expired or revoked.");
            }
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>Replace <paramref name="path"/> with <paramref name="text"/>
    /// in UTF-8 with no byte order mark, encoded into a rented buffer rather
    /// than an array of its own.</summary>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be written.</exception>
    public static void Replace(string path, string text, Func<bool> allowed)
    {
        byte[] rented = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetByteCount(text));

        try
        {
            int written = Encoding.UTF8.GetBytes(text, rented);
            Replace(path, rented.AsSpan(0, written), allowed);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}
