using System.IO.Pipelines;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Xmip.Operate;

namespace Xmip.Surface.Relay;

/// <summary>
/// One browser's connection as Kestrel serves it, over a session whose TLS
/// the runtime terminated (section 21): what the browser sends is read on a
/// thread of its own into the connection's input, and what Kestrel writes
/// is sent from another, so the two directions never wait on each other.
/// It carries an <see cref="ITlsConnectionFeature"/> holding the certificate
/// the browser presented, which the runtime verified against the host's
/// anchors, so <c>ConnectionInfo.ClientCertificate</c> reads it and Kestrel's
/// scheme is <c>https</c>, and a <see cref="ProvenConnection"/> holding who
/// the runtime's authentication gate answered the browser is, the one thing
/// <see cref="ProvenCaller"/> reads.
/// </summary>
internal sealed class SecureConnection
    : ConnectionContext, ITlsConnectionFeature, IConnectionLifetimeFeature
{
    // As much as one read takes off the session at once: a TLS record's worth.
    private const int Chunk = 16 * 1024;

    private readonly SecureSurfaceSession _session;

    private readonly Pipe _input = new(new PipeOptions(useSynchronizationContext: false));

    private readonly Pipe _output = new(new PipeOptions(useSynchronizationContext: false));

    private readonly CancellationTokenSource _closed = new();

    private readonly TaskCompletionSource _reading =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource _writing =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public SecureConnection(SecureSurfaceSession session)
    {
        _session = session;
        ConnectionId = $"xmip-secure-{Guid.NewGuid():n}";
        Transport = new DuplexPipe(_input.Reader, _output.Writer);
        LocalEndPoint = Parsed(session.Local);
        RemoteEndPoint = Parsed(session.Remote);
        ClientCertificate = session.Presented.Length == 0
            ? null
            : X509CertificateLoader.LoadCertificate(session.Presented.Span);
        ConnectionClosed = _closed.Token;
        Features.Set(new ProvenConnection(session.Caller));
        Features.Set<ITlsConnectionFeature>(this);
        Features.Set<IConnectionLifetimeFeature>(this);
    }

    /// <inheritdoc />
    public override string ConnectionId { get; set; }

    /// <inheritdoc />
    public override IFeatureCollection Features { get; } = new FeatureCollection();

    /// <inheritdoc />
    public override IDictionary<object, object?> Items { get; set; } =
        new Dictionary<object, object?>();

    /// <inheritdoc />
    public override IDuplexPipe Transport { get; set; }

    /// <summary>The certificate the browser presented, verified by the
    /// runtime against the host's anchors; null where it presented
    /// none.</summary>
    public X509Certificate2? ClientCertificate { get; set; }

    /// <summary>Start both directions, each on a thread of its own.</summary>
    public void Start()
    {
        Pumped(Read, _reading, "xmip-secure-read");
        Pumped(Write, _writing, "xmip-secure-write");
    }

    /// <inheritdoc />
    public Task<X509Certificate2?> GetClientCertificateAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(ClientCertificate);
    }

    /// <inheritdoc />
    public override void Abort(ConnectionAbortedException abortReason)
    {
        _session.Close();
        _output.Reader.CancelPendingRead();
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        _session.Close();
        _output.Reader.CancelPendingRead();
        await Task.WhenAll(_reading.Task, _writing.Task).ConfigureAwait(false);
        _session.Dispose();
        ClientCertificate?.Dispose();
        _closed.Dispose();
        await base.DisposeAsync().ConfigureAwait(false);
    }

    // A pump on a thread of its own. Kestrel ends a pipe with an exception
    // where its own work on the connection failed, and the pipe throws it
    // here: it is this connection's end, and never the web host's process.
    private void Pumped(Action pump, TaskCompletionSource done, string name)
    {
        Thread thread = new(() =>
        {
            try
            {
                pump();
            }
#pragma warning disable CA1031 // Whatever it is, it must not end the host's process.
            catch (Exception)
#pragma warning restore CA1031
            {
                _session.Close();
            }
            finally
            {
                done.TrySetResult();
            }
        })
        {
            IsBackground = true,
            Name = name,
        };
        thread.Start();
    }

    // What the browser sends, into the connection's input, until it ends or
    // Kestrel reads no more; then the connection is said to be closed.
    private void Read()
    {
        try
        {
            while (true)
            {
                Memory<byte> room = _input.Writer.GetMemory(Chunk);
                int read = _session.Read(room.Span);

                if (read <= 0)
                {
                    break;
                }

                _input.Writer.Advance(read);
                FlushResult flushed = _input.Writer.FlushAsync().AsTask().GetAwaiter().GetResult();

                if (flushed.IsCompleted || flushed.IsCanceled)
                {
                    break;
                }
            }
        }
        finally
        {
            _input.Writer.Complete();
            _closed.Cancel();
        }
    }

    // What Kestrel writes, sent to the browser, until Kestrel writes no more
    // or the browser is gone; then the session is closed.
    private void Write()
    {
        try
        {
            while (true)
            {
                ReadResult taken = _output.Reader.ReadAsync().AsTask().GetAwaiter().GetResult();
                bool sent = true;

                foreach (ReadOnlyMemory<byte> segment in taken.Buffer)
                {
                    if (!(sent = _session.Write(segment.Span)))
                    {
                        break;
                    }
                }

                _output.Reader.AdvanceTo(taken.Buffer.End);

                if (!sent || taken.IsCompleted || taken.IsCanceled)
                {
                    break;
                }
            }
        }
        finally
        {
            _output.Reader.Complete();
            _session.Close();
        }
    }

    private static IPEndPoint? Parsed(string end)
    {
        return IPEndPoint.TryParse(end, out IPEndPoint? parsed) ? parsed : null;
    }

    private sealed class DuplexPipe(PipeReader input, PipeWriter output) : IDuplexPipe
    {
        public PipeReader Input { get; } = input;

        public PipeWriter Output { get; } = output;
    }
}
