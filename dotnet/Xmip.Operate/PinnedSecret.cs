using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace Xmip.Operate;

/// <summary>
/// A secret — a value, a private key — held as UTF-8 in an array of its own,
/// pinned so the collector leaves no copy behind, and overwritten when
/// disposed: the one way a secret reaches the runtime, never as a .NET
/// string (ADR-0009). A string crossing as text is copied into memory the
/// marshaller does not overwrite (XmipStrFromString), so a secret never
/// crosses as one.
/// </summary>
public sealed class PinnedSecret : IDisposable
{
    private readonly byte[] _bytes;

    private PinnedSecret(int length)
    {
        _bytes = GC.AllocateArray<byte>(length, pinned: true);
    }

    /// <summary>The secret as UTF-8, good until disposed.</summary>
    public ReadOnlySpan<byte> Utf8 => _bytes;

    /// <summary>The secret <paramref name="secret"/> holds, read once from
    /// its protected memory, which is zeroed and freed at once.</summary>
    public static PinnedSecret From(SecureString secret)
    {
        ArgumentNullException.ThrowIfNull(secret);

        nint unicode = Marshal.SecureStringToGlobalAllocUnicode(secret);

        try
        {
            unsafe
            {
                ReadOnlySpan<char> chars = new((char*)unicode, secret.Length);
                PinnedSecret pinned = new(Encoding.UTF8.GetByteCount(chars));

                Encoding.UTF8.GetBytes(chars, pinned._bytes);
                return pinned;
            }
        }
        finally
        {
            unsafe
            {
                Marshal.ZeroFreeGlobalAllocUnicode(unicode);
            }
        }
    }

    /// <summary>The secret the file at <paramref name="path"/> holds, its
    /// bytes read straight into the pinned array.</summary>
    public static PinnedSecret Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        using FileStream file = new(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0);
        PinnedSecret pinned = new(checked((int)file.Length));

        try
        {
            file.ReadExactly(pinned._bytes);
        }
        catch
        {
            // Whatever was read is overwritten before the failure goes on.
            pinned.Dispose();
            throw;
        }

        return pinned;
    }

    /// <summary>As <see cref="Read"/>, without holding a thread while the
    /// file is read.</summary>
    public static ValueTask<PinnedSecret> ReadAsync(
        string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);

        return ReadingAsync(path, cancellationToken);
    }

    /// <summary>Overwrites the secret; twice does nothing more.</summary>
    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_bytes);
    }

    // The checked path read: the bytes go straight into the pinned array,
    // unbuffered, and are overwritten where the read fails.
    private static async ValueTask<PinnedSecret> ReadingAsync(
        string path, CancellationToken cancellationToken)
    {
        FileStream file = new(
            path,
            new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.Read,
                BufferSize = 0,
                Options = FileOptions.Asynchronous,
            });

        await using (file.ConfigureAwait(false))
        {
            PinnedSecret pinned = new(checked((int)file.Length));

            try
            {
                await file.ReadExactlyAsync(pinned._bytes, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                pinned.Dispose();
                throw;
            }

            return pinned;
        }
    }
}
