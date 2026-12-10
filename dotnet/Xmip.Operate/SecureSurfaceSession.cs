using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>
/// One browser's connection to a web host, its handshake finished by the
/// runtime in Xmip's own TLS (section 21): read on one thread and written
/// on another at once, as a web server pumps it. <see cref="Close"/> from
/// any thread wakes a read waiting; <see cref="Dispose"/> closes it and
/// frees it once every call in flight has returned
/// (<see cref="SessionHandle"/>).
/// </summary>
public sealed class SecureSurfaceSession : IDisposable
{
    // The certificate a browser presented, DER, fits this first; a longer
    // one is asked again at its length.
    private const int Certificate = 16 * 1024;

    // Who the gate proved fits this, a distinguished name; asked once, as
    // asking again would hold the caller again.
    private const int Proven = 16 * 1024;

    // Both ends fit this first: host:port twice.
    private const int Endpoints = 256;

    private readonly SessionHandle _handle;

    private bool _disposed;

    internal SecureSurfaceSession(RuntimeSecurityRoles callers, SessionHandle handle)
    {
        _handle = handle;
        Presented = NativeAnswer.Ask(
            handle,
            Certificate,
            static (session, into, out length) => RuntimeExports.SessionPeer(
                session, into, (nuint)into.Length, out length),
            static (_, _, presented) => presented.ToArray());

        Span<ulong> caller = [0];
        _ = NativeOnce.Ask(
            new Proving { Session = handle, Caller = caller },
            Proven,
            static (proving, into, out length) => RuntimeExports.CallerProven(
                proving.Session, out proving.Caller[0], into, (nuint)into.Length, out length),
            out string name);
        Caller = callers.Held(caller[0], name);

        (string local, string remote) = NativeAnswer.Ask(
            handle,
            Endpoints,
            static (session, into, out length) => RuntimeExports.SessionEnds(
                session, into, (nuint)into.Length, out length),
            static (_, _, said) => Ends(said));
        Local = local;
        Remote = remote;
    }

    // The two ends the runtime says, `local remote`, each read from the
    // UTF-8 where it lies, with no array of parts.
    private static (string Local, string Remote) Ends(ReadOnlySpan<byte> said)
    {
        int space = said.IndexOf((byte)' ');

        if (space < 0)
        {
            return (Encoding.UTF8.GetString(said), string.Empty);
        }

        ReadOnlySpan<byte> rest = said[(space + 1)..];
        int next = rest.IndexOf((byte)' ');

        return (
            Encoding.UTF8.GetString(said[..space]),
            Encoding.UTF8.GetString(next < 0 ? rest : rest[..next]));
    }

    /// <summary>The leaf certificate the browser presented, DER, which the
    /// runtime has verified against the listener's anchors; empty where it
    /// presented none.</summary>
    public ReadOnlyMemory<byte> Presented { get; }

    /// <summary>Who the browser is, proven: the caller the runtime's
    /// authentication gate answered for its certificate, held behind a
    /// handle (<c>xmip_caller_proven_v1</c>), its name a distinguished name
    /// for display; null where it presented none or the gate refused it
    /// (ADR-0009, amendment 2026-11-01). The session's own: released when
    /// the session is disposed, so whatever outlives it holds its
    /// own (<see cref="HeldCaller.Hold"/>).</summary>
    public HeldCaller? Caller { get; }

    /// <summary>Where the connection was accepted, <c>host:port</c>.</summary>
    public string Local { get; }

    /// <summary>Where the browser is, <c>host:port</c>.</summary>
    public string Remote { get; }

    /// <summary>
    /// What the browser sent next, into <paramref name="buffer"/>, waiting
    /// for it: how many bytes, 0 once the connection has ended, -1 where a
    /// record could not be read.
    /// </summary>
    public int Read(Span<byte> buffer)
    {
        if (!Enter())
        {
            return 0;
        }

        try
        {
            XmipStatus status = RuntimeExports.SessionRead(
                _handle, buffer, (nuint)buffer.Length, out nuint length);

            return status == XmipStatus.Ok ? (int)length : -1;
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Write <paramref name="bytes"/> whole and send them: false
    /// where the connection has ended.</summary>
    public bool Write(ReadOnlySpan<byte> bytes)
    {
        if (!Enter())
        {
            return false;
        }

        try
        {
            return RuntimeExports.SessionWrite(_handle, bytes) == XmipStatus.Ok;
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Close: the browser told where no write holds the connection,
    /// the socket shut both ways, a read waiting woken to its end. From any
    /// thread.</summary>
    public void Close()
    {
        if (!Enter())
        {
            return;
        }

        try
        {
            RuntimeExports.SessionClose(_handle);
        }
        finally
        {
            Exit();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        // A call in flight is woken by the close; the handle is freed once
        // the last has returned.
        RuntimeExports.SessionClose(_handle);
        _handle.Dispose();
        Caller?.Dispose();
    }

    // A call crosses only while the session is not disposed, the handle held
    // until it returns.
    private bool Enter()
    {
        return !Volatile.Read(ref _disposed) && HandleHold.Enter(_handle);
    }

    private void Exit()
    {
        HandleHold.Exit(_handle);
    }

    // What the proven caller is asked with, and where its handle is put.
    private readonly ref struct Proving
    {
        internal SessionHandle Session { get; init; }
        internal Span<ulong> Caller { get; init; }
    }
}
