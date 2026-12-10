using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// A browser's session as a web host takes it, over the runtime's own TLS
/// (section 21): a listener under a test authority, a client presenting a
/// certificate or none, and the session the runtime accepted, whose caller
/// its gate proved and holds (ADR-0009, amendment 2026-11-01) — the one way
/// a test comes by a caller the runtime holds for a certificate, as a host
/// does. Disposing ends the session, the client and the listener.
/// </summary>
internal sealed class ProvenSession : IDisposable
{
    private readonly SecureSurfaceListener _listener;

    private readonly TcpClient _tcp;

    private readonly SslStream _client;

    public ProvenSession(TestAuthority authority, X509Certificate2? certificate)
    {
        (string hostCertificate, string hostKey) = authority.Server();
        using PinnedSecret key = PinnedSecret.Read(hostKey);
        RuntimeSecureSurface hosting = RuntimeLibrary.Section(
            static rules => rules.Hosting, RuntimeSecureSurface.Entrypoints);
        _listener = hosting.TryOpen(
            Protection.Tls,
            "127.0.0.1:0",
            File.ReadAllText(hostCertificate),
            key.Utf8,
            File.ReadAllText(authority.Anchor),
            out SecureSurfaceListener? opened,
            out string? reason) ? opened : throw new InvalidOperationException(reason);

        string[] address = _listener.Address.Split(':');
        _tcp = new TcpClient(address[0], int.Parse(address[1], null));
        byte[] trusted = X509CertificateLoader.LoadCertificateFromFile(authority.Anchor).RawData;
        _client = new SslStream(_tcp.GetStream(), false, (_, offered, _, _) =>
        {
            // The host is checked against the test authority alone.
            using X509Chain chain = new();
            using X509Certificate2 root = X509CertificateLoader.LoadCertificate(trusted);
            using X509Certificate2? host = offered is null ? null : new X509Certificate2(offered);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(root);
            return host is not null && chain.Build(host);
        });
        Task handshake = _client.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "127.0.0.1",
            ClientCertificates = certificate is null ? null : [certificate],
            ApplicationProtocols = [SslApplicationProtocol.Http11],
        });

        SecureSurfaceAccepted accepted = _listener.Accept();
        handshake.GetAwaiter().GetResult();
        Session = accepted switch
        {
            HandshakeFinished taken => taken.Session,
            BrowserRefused no => throw new InvalidOperationException(no.Said),
            HandshakeFailed no => throw new InvalidOperationException(no.Said),
            ListenerStopped => throw new InvalidOperationException("stopped"),
            null => throw UnionDefault.Of<SecureSurfaceAccepted>(),
        };
    }

    /// <summary>The session the runtime accepted.</summary>
    public SecureSurfaceSession Session { get; }

    /// <summary>Stop the listener: every caller its sessions proved is
    /// revoked.</summary>
    public void Stop()
    {
        _listener.Stop();
    }

    public void Dispose()
    {
        Session.Dispose();
        _client.Dispose();
        _tcp.Dispose();
        _listener.Dispose();
    }

    /// <summary>A certificate and its key as a client presents them: Windows's
    /// TLS stack presents no key held only in memory, which a PEM key
    /// becomes, so the pair goes through PKCS#12 first.</summary>
    public static X509Certificate2 Presentable((string Certificate, string Key) pair)
    {
        using X509Certificate2 paired =
            X509Certificate2.CreateFromPemFile(pair.Certificate, pair.Key);

        return X509CertificateLoader.LoadPkcs12(paired.Export(X509ContentType.Pkcs12), null);
    }
}
