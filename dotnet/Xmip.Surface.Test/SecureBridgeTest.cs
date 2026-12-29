using System.Buffers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Http.Features;
using Xmip.Abi.Operate;
using Xmip.Surface.Relay;

namespace Xmip.Surface.Test;

/// <summary>
/// The bridge between the runtime's TLS and Kestrel stands whatever one
/// connection does: a pipe Kestrel ends with an exception ends that
/// connection alone, and a certificate of any length is read whole. An
/// exception let out of a pump would end this test's own process.
/// </summary>
public sealed class SecureBridgeTest
{
    [Fact]
    public async Task APipeEndedWithAnExceptionEndsItsConnectionAndTheNextIsServed()
    {
        using TestAuthority authority = new("bridge");
        CancellationToken cancelled = TestContext.Current.CancellationToken;
        SecureTransport transport = new(
            Protection.Tls, TestHost.Tls(authority, authority.Server()), null);
        await using IConnectionListener listener = await transport
            .BindAsync(new SecureEndPoint("127.0.0.1", 0), cancelled).ConfigureAwait(true);

        using TcpClient broken = new();
        await using SslStream first = await Connected(broken, transport, null).ConfigureAwait(true);
        ConnectionContext one = Assert.IsType<ConnectionContext>(
            await listener.AcceptAsync(cancelled).ConfigureAwait(true), exactMatch: false);
        await one.Transport.Input
            .CompleteAsync(new InvalidOperationException("the reader failed"))
            .ConfigureAwait(true);
        await one.Transport.Output
            .CompleteAsync(new InvalidOperationException("the writer failed"))
            .ConfigureAwait(true);
        await first.WriteAsync("heard by no one"u8.ToArray(), cancelled).ConfigureAwait(true);
        // Both pumps have ended once it is disposed.
        await one.DisposeAsync().ConfigureAwait(true);

        using TcpClient after = new();
        await using SslStream second = await Connected(after, transport, null).ConfigureAwait(true);
        await using ConnectionContext two = Assert.IsType<ConnectionContext>(
            await listener.AcceptAsync(cancelled).ConfigureAwait(true), exactMatch: false);
        await second.WriteAsync("get"u8.ToArray(), cancelled).ConfigureAwait(true);
        System.IO.Pipelines.ReadResult read =
            await two.Transport.Input.ReadAtLeastAsync(3, cancelled).ConfigureAwait(true);
        Assert.Equal("get"u8.ToArray(), read.Buffer.ToArray());
    }

    [Fact]
    public async Task ACertificateLongerThanTheFirstReadIsReadWhole()
    {
        using TestAuthority authority = new("long");
        using X509Certificate2 longest = ProvenSession.Presentable(authority.LongClient(20_000));
        CancellationToken cancelled = TestContext.Current.CancellationToken;
        SecureTransport transport = new(
            Protection.Tls, TestHost.Tls(authority, authority.Server()), null);
        await using IConnectionListener listener = await transport
            .BindAsync(new SecureEndPoint("127.0.0.1", 0), cancelled).ConfigureAwait(true);

        using TcpClient tcp = new();
        await using SslStream client =
            await Connected(tcp, transport, longest).ConfigureAwait(true);
        await using ConnectionContext taken = Assert.IsType<ConnectionContext>(
            await listener.AcceptAsync(cancelled).ConfigureAwait(true), exactMatch: false);

        Assert.Equal(
            longest.RawData,
            taken.Features.Get<ITlsConnectionFeature>()?.ClientCertificate?.RawData);
    }

    // A browser's handshake with the one address transport bound. The host is
    // not what is tested: any certificate of its is taken.
    private static async Task<SslStream> Connected(
        TcpClient tcp, SecureTransport transport, X509Certificate2? certificate)
    {
        SecureEndPoint bound = transport.Bound[0];
        await tcp.ConnectAsync(bound.Host, bound.Port).ConfigureAwait(false);
#pragma warning disable CA5359 // The host's certificate is not what is tested.
        SslStream client = new(tcp.GetStream(), false, (_, _, _, _) => true);
#pragma warning restore CA5359
        await client.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "127.0.0.1",
            ClientCertificates = certificate is null ? null : [certificate],
            ApplicationProtocols = [SslApplicationProtocol.Http11],
        }).ConfigureAwait(false);
        return client;
    }
}
