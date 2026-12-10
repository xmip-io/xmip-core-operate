using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>
/// A web host's HTTPS listener in Xmip's own TLS (section 21): each
/// browser's handshake finished by the runtime, a browser whose certificate
/// the anchors refuse told and never accepted, one presenting none let
/// through. <see cref="Stop"/> from any thread wakes every
/// <see cref="Accept"/>; <see cref="Dispose"/> stops it and frees it once
/// every accept in flight has returned (<see cref="ListenerHandle"/>). A
/// session it handed over stays its holder's.
/// </summary>
public sealed class SecureSurfaceListener : IDisposable
{
    // Where it listens fits this first: host:port.
    private const int Endpoint = 256;

    private readonly RuntimeSecurityRoles _callers;

    private readonly ListenerHandle _handle;

    private bool _disposed;

    internal SecureSurfaceListener(RuntimeSecurityRoles callers, ListenerHandle handle)
    {
        _callers = callers;
        _handle = handle;
        Address = NativeAnswer.Ask(
            handle,
            Endpoint,
            static (listener, into, out length) => RuntimeExports.ListenerAddress(
                listener, into, (nuint)into.Length, out length),
            static (_, _, address) => Encoding.UTF8.GetString(address));
    }

    /// <summary>Where it listens, <c>host:port</c>, the port a bind to port 0
    /// was given included.</summary>
    public string Address { get; }

    /// <summary>
    /// The next connection whose handshake finished, waiting until there is
    /// one: a session, or a handshake that did not finish — refused by the
    /// anchors, or for any other reason — which never ends the listener, or
    /// <see cref="ListenerStopped"/> once it is stopped or disposed.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "The caller owns a finished session; a refused one is disposed here.")]
    [SuppressMessage("Style", "IDE0072:Add missing cases",
        Justification = "XmipStatus is extensible: a module may add values.")]
    public SecureSurfaceAccepted Accept()
    {
        if (!Enter())
        {
            return new ListenerStopped();
        }

        try
        {
            Span<byte> report = stackalloc byte[RuntimeRemotes.Report];
            XmipStatus status = RuntimeExports.ListenerAccept(
                _handle,
                out SessionHandle session,
                report,
                (nuint)report.Length,
                out nuint length);

            if (status == XmipStatus.Ok && !session.IsInvalid)
            {
                return new HandshakeFinished(
                    new SecureSurfaceSession(_callers, session));
            }

            session.Dispose();
            string said = RuntimeRemotes.Said(report, length);

            return status switch
            {
                XmipStatus.Cancelled => new ListenerStopped(),
                XmipStatus.Auth => new BrowserRefused(said),
                _ => new HandshakeFailed(said),
            };
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Stop: nothing accepted after, every accept waiting woken. From
    /// any thread.</summary>
    public void Stop()
    {
        if (!Enter())
        {
            return;
        }

        try
        {
            RuntimeExports.ListenerStop(_handle);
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

        // A stopped listener answers every accept at once; the handle is
        // freed once the last has returned.
        RuntimeExports.ListenerStop(_handle);
        _handle.Dispose();
    }

    // A call crosses only while the listener is not disposed, the handle
    // held until it returns.
    private bool Enter()
    {
        return !Volatile.Read(ref _disposed) && HandleHold.Enter(_handle);
    }

    private void Exit()
    {
        HandleHold.Exit(_handle);
    }
}
