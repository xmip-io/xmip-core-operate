using System.Net;
using System.Threading.Channels;
using Microsoft.AspNetCore.Connections;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Relay;

/// <summary>
/// Kestrel's listener over the runtime's HTTPS listener (section 21): one
/// thread of its own takes each connection whose handshake the runtime
/// finished and hands it to Kestrel's accept. A browser whose certificate
/// the anchors refused is told to <c>refused</c> — the host's audit — and
/// one that did not finish for any other reason, a probe that connects and
/// hangs up among them, is passed over; neither ends the listener.
/// </summary>
internal sealed class SecureListener : IConnectionListener
{
    private readonly SecureSurfaceListener _listener;

    private readonly Action<string>? _refused;

    private readonly Channel<SecureSurfaceSession> _finished =
        Channel.CreateUnbounded<SecureSurfaceSession>(
            new UnboundedChannelOptions { SingleWriter = true });

    private readonly TaskCompletionSource _accepting =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public SecureListener(
        SecureSurfaceListener listener, SecureEndPoint bound, Action<string>? refused)
    {
        _listener = listener;
        _refused = refused;
        EndPoint = bound;

        Thread thread = new(Accepting) { IsBackground = true, Name = "xmip-secure-accept" };
        thread.Start();
    }

    /// <inheritdoc />
    public EndPoint EndPoint { get; }

    /// <inheritdoc />
    public async ValueTask<ConnectionContext?> AcceptAsync(
        CancellationToken cancellationToken = default)
    {
        ChannelReader<SecureSurfaceSession> reader = _finished.Reader;

        while (await reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
        {
#pragma warning disable CA2000 // Kestrel owns the connection returned, and it the session
            if (reader.TryRead(out SecureSurfaceSession? session)
                && Made(session) is { } connection)
#pragma warning restore CA2000
            {
                return connection;
            }
        }

        // Unbound, the channel completed: Kestrel's accept loop ends on null.
        return null;
    }

    /// <inheritdoc />
    public ValueTask UnbindAsync(CancellationToken cancellationToken = default)
    {
        _listener.Stop();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _listener.Stop();
        await _accepting.Task.ConfigureAwait(false);
        _listener.Dispose();

        // A session finished and never taken is closed here.
        while (_finished.Reader.TryRead(out SecureSurfaceSession? left))
        {
            left.Dispose();
        }
    }

    // The connection Kestrel owns, and it the session; null where it cannot
    // be made, which refuses that browser alone: its session is closed, the
    // host told, and the accept goes on for the others.
    private SecureConnection? Made(SecureSurfaceSession session)
    {
        try
        {
            SecureConnection connection = new(session);
            connection.Start();
            return connection;
        }
#pragma warning disable CA1031 // Whatever it is, it must not end the host's accept loop.
        catch (Exception failed)
#pragma warning restore CA1031
        {
            session.Dispose();
            _ = Tell($"REFUSED. The connection from {session.Remote}: {failed.Message}");
            return null;
        }
    }

    private void Accepting()
    {
        try
        {
            bool open = true;

            while (open)
            {
                open = Took(_listener.Accept());
            }
        }
        finally
        {
            _finished.Writer.TryComplete();
            _accepting.TrySetResult();
        }
    }

    // One accept's answer, every case named: false once the listener is
    // stopped, and the loop ends.
    private bool Took(SecureSurfaceAccepted accepted)
    {
        return accepted switch
        {
            HandshakeFinished taken => Hand(taken.Session),
            BrowserRefused no => Tell(no.Said),
            HandshakeFailed => true,
            ListenerStopped => false,
            null => throw UnionDefault.Of<SecureSurfaceAccepted>(),
        };
    }

    private bool Hand(SecureSurfaceSession session)
    {
        if (!_finished.Writer.TryWrite(session))
        {
            session.Dispose();
        }

        return true;
    }

    private bool Tell(string said)
    {
        _refused?.Invoke(said);
        return true;
    }
}
