using System.Buffers;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// A file replaced whole, so a reader never sees half of it, by the one
/// writer Xmip replaces a file with
/// (<see cref="RuntimeDocuments.Keep"/>): on storage, its directory synced,
/// once this returns, and as it was where this throws.
/// </summary>
internal static class WholeFile
{
    /// <summary>Replace <paramref name="path"/> with <paramref name="bytes"/>,
    /// where <paramref name="allowed"/> still says so once they are on
    /// storage.</summary>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be written.</exception>
    public static void Replace(string path, ReadOnlySpan<byte> bytes, Func<bool> allowed)
    {
        XmipStatus status =
            RuntimeLibrary.Rules.Documents.Keep(path, bytes, allowed, out string said);

        if (status != XmipStatus.Ok)
        {
            throw status == XmipStatus.Auth
                ? new UnauthorizedAccessException(said)
                : new IOException(said);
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
