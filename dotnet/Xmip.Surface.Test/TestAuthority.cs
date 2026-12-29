using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// A certificate authority for one test, written as the PEM files a host's
/// document names (ADR-0034 clause 4: the tests exercise usage with a
/// stand-in authority and are honest that it issues nothing real). Its
/// anchor, a server certificate for this machine and a client certificate
/// land in a directory of their own, deleted with the authority.
/// </summary>
internal sealed class TestAuthority : IDisposable
{
    /// <summary>The purpose a server's certificate is for.</summary>
    public const string ServerAuthentication = "1.3.6.1.5.5.7.3.1";

    /// <summary>The purpose a client's certificate is for.</summary>
    public const string ClientAuthentication = "1.3.6.1.5.5.7.3.2";

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private readonly X509Certificate2 _anchor;

    private readonly TestFolder _place;

    public TestAuthority(string name)
    {
        _place = new TestFolder($"tls-{name}");

        CertificateRequest request =
            new($"CN=Xmip test anchor {name}", _key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(
            new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        _anchor = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(1));

        Anchor = Path.Combine(Directory, "anchor.pem");
        File.WriteAllText(Anchor, _anchor.ExportCertificatePem());
    }

    /// <summary>Where this authority's files are.</summary>
    public string Directory => _place.Path;

    /// <summary>The anchor's PEM, what a peer trusts.</summary>
    public string Anchor { get; }

    /// <summary>A server certificate for 127.0.0.1 and localhost, as a
    /// certificate and a key file.</summary>
    public (string Certificate, string PrivateKey) Server()
    {
        return Issue("server", ServerAuthentication);
    }

    /// <summary>A client certificate for a remote surface.</summary>
    public (string Certificate, string PrivateKey) Client()
    {
        return Issue("client", ClientAuthentication);
    }

    /// <summary>A client certificate whose subject is
    /// <c>CN=xmip-&lt;name&gt;</c>, a person's as an operator certificate
    /// names one.</summary>
    public (string Certificate, string PrivateKey) Client(string name)
    {
        return Issue(name, ClientAuthentication);
    }

    /// <summary>A client certificate <paramref name="padding"/> bytes longer
    /// than one is, by an extension no one reads.</summary>
    public (string Certificate, string PrivateKey) LongClient(int padding)
    {
        return Issue("long", ClientAuthentication, padding);
    }

    /// <summary>
    /// This authority kept as the cluster's is (<c>xmip-core-provision</c>'s
    /// <c>authority.pem</c> and <c>authority.key</c>) beside a node's slice
    /// declaring it in <c>[provision.operator]</c> (ADR-0034, amendment
    /// 2026-10-15), signed by it through <c>xmip_cluster_signed_slice_v1</c>
    /// (ADR-0031, amendment 2026-11-19); the slice's path.
    /// </summary>
    public string Kept()
    {
        string folder = System.IO.Directory.CreateDirectory(
            Path.Combine(Directory, "config")).FullName;
        string kept = System.IO.Directory.CreateDirectory(
            Path.Combine(folder, "authority")).FullName;
        File.WriteAllText(Path.Combine(kept, "authority.pem"), _anchor.ExportCertificatePem());
        File.WriteAllText(Path.Combine(kept, "authority.key"), _key.ExportPkcs8PrivateKeyPem());

        const string Cluster = "[service]\nname = \"n\"\n\n[nodes.d.provision.operator]\n"
            + "authority = \"authority\"\nlifetime = \"1h\"\n";
        RuntimeDesign design = RuntimeLibrary.Section(
            static rules => rules.Design, RuntimeDesign.Entrypoints);
        Assert.True(
            design.TrySignedSlice(Cluster, "d", "c", kept, out string? answer, out string? refused),
            refused);
        using System.Text.Json.JsonDocument signed = System.Text.Json.JsonDocument.Parse(answer);
        string configuration = Path.Combine(folder, "node.xmip");
        File.WriteAllText(configuration, signed.RootElement.GetProperty("text").GetString());
        return configuration;
    }

    public void Dispose()
    {
        _anchor.Dispose();
        _key.Dispose();
        _place.Dispose();
    }

    private (string Certificate, string PrivateKey) Issue(
        string name, string purpose, int padding = 0)
    {
        using ECDsa leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new($"CN=xmip-{name}", leafKey, HashAlgorithmName.SHA256);
        SubjectAlternativeNameBuilder names = new();
        names.AddIpAddress(IPAddress.Loopback);
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension([new Oid(purpose)], false));
        request.CertificateExtensions.Add(
            X509AuthorityKeyIdentifierExtension.CreateFromCertificate(_anchor, true, false));

        if (padding > 0)
        {
            AsnWriter written = new(AsnEncodingRules.DER);
            written.WriteOctetString(new byte[padding]);
            request.CertificateExtensions.Add(
                new X509Extension(new Oid("1.3.6.1.4.1.99999.1"), written.Encode(), false));
        }

        using X509Certificate2 issued = request.Create(
            _anchor,
            DateTimeOffset.UtcNow.AddMinutes(-30),
            DateTimeOffset.UtcNow.AddHours(12),
            RandomNumberGenerator.GetBytes(16));

        string certificate = Path.Combine(Directory, $"{name}.pem");
        string privateKey = Path.Combine(Directory, $"{name}.key");
        File.WriteAllText(certificate, issued.ExportCertificatePem());
        File.WriteAllText(privateKey, leafKey.ExportPkcs8PrivateKeyPem());

        return (certificate, privateKey);
    }
}
