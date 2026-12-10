using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeCertificates"/> crosses section 19 of
/// <c>xmip_operate.h</c> to the runtime this estate built. The purpose's
/// rules and the signing are tested in Rust, where they are written
/// (<c>xmip-core-provision</c>'s <c>purpose.rs</c> and <c>issuer.rs</c>);
/// these prove the crossing: a request made and signed by an authority kept
/// in a folder, read back here as an X.509 certificate for client
/// authentication alone naming the person, and a refusal carried as the
/// runtime's sentence.
/// </summary>
public sealed class RuntimeCertificatesTest
{
    private const string Person = "alice@example.org";

    private static RuntimeCertificates Certificates => RuntimeRulesTest.Rules.Certificates;

    [Fact]
    public void ARequestIsWrittenForAPersonAndANameThatIsNoneIsRefused()
    {
        using TestFolder place = new("operate-request");

        string folder = place.Inside("phone");
        Assert.True(
            Certificates.TryRequest(Person, folder, out string? key, out string? request, out _));
        Assert.Equal(Path.Combine(folder, "operator.key"), key);
        Assert.Contains("PRIVATE KEY", File.ReadAllText(key), StringComparison.Ordinal);
        Assert.Contains(
            "CERTIFICATE REQUEST", File.ReadAllText(request), StringComparison.Ordinal);

        Assert.False(Certificates.TryRequest(Person, folder, out _, out _, out string? there));
        Assert.Contains("nothing is overwritten", there, StringComparison.Ordinal);

        string other = place.Inside("other");
        Assert.False(
            Certificates.TryRequest("CN=alice", other, out _, out _, out string? refused));
        Assert.Contains("person", refused, StringComparison.Ordinal);
        Assert.False(Directory.Exists(other) && Directory.EnumerateFiles(other).Any());
    }

    [Fact]
    public void AChainIsKeptWholeReplacedWhereAskedAndElseNeverOverAFile()
    {
        using TestFolder place = new("operate-keep");

        string chain = Path.Combine(place.Path, "phone", "operator.pem");
        Assert.True(Certificates.TryKeep(chain, "first", false, out string? refused), refused);
        Assert.False(Certificates.TryKeep(chain, "over", false, out refused));
        Assert.Contains("nothing is overwritten", refused, StringComparison.Ordinal);
        Assert.Equal("first", File.ReadAllText(chain));

        Assert.True(Certificates.TryKeep(chain, "renewed", true, out refused), refused);
        Assert.Equal("renewed", File.ReadAllText(chain));
        Assert.Single(Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(chain)!));
    }

    [Fact]
    public void AKeepersTwoHalvesMakeARequestFromEitherFormOfItsPublicKey()
    {
        using ECDsa keeper = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        ECParameters held = keeper.ExportParameters(includePrivateParameters: false);
        byte[] point = [0x04, .. held.Q.X!, .. held.Q.Y!];

        foreach (byte[] publicKey in new[] { keeper.ExportSubjectPublicKeyInfo(), point })
        {
            Assert.True(
                Certificates.TryInformation(
                    Person, publicKey, out byte[]? information, out string? no),
                no);
            byte[] signature = keeper.SignData(
                information, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            Assert.True(
                Certificates.TryAssemble(information, signature, out string? request, out no), no);

            CertificateRequest read = CertificateRequest.LoadSigningRequestPem(
                request, HashAlgorithmName.SHA256);
            Assert.Equal($"CN={Person}", read.SubjectName.Name);
        }

        Assert.True(Certificates.TryInformation(Person, point, out byte[]? signed, out _));
        byte[] fixedWidth = keeper.SignData(signed, HashAlgorithmName.SHA256);
        Assert.False(Certificates.TryAssemble(signed, fixedWidth, out _, out string? refused));
        Assert.Contains("DER", refused, StringComparison.Ordinal);
        Assert.False(Certificates.TryInformation(Person, [1, 2, 3], out _, out refused));
        Assert.False(string.IsNullOrEmpty(refused));
    }

    [Fact]
    public void ARequestIsSignedForClientAuthenticationAloneByTheAuthorityTheTableNames()
    {
        using TestFolder place = new("operate-certificate");

        string configuration = Authority(place.Path);
        Assert.True(Certificates.TryRequest(
            Person, place.Inside("phone"), out _, out string? written, out _));
        string request = File.ReadAllText(written);

        Assert.True(
            Certificates.TrySign(configuration, request, out string? chain, out string? refused),
            refused);

        using X509Certificate2 leaf = X509Certificate2.CreateFromPem(chain);
        Assert.Equal($"CN={Person}", leaf.Subject);
        Assert.Equal("CN=test cluster authority", leaf.Issuer);
        X509EnhancedKeyUsageExtension usage =
            leaf.Extensions.OfType<X509EnhancedKeyUsageExtension>().Single();
        Assert.Equal(
            ["1.3.6.1.5.5.7.3.2"],
            usage.EnhancedKeyUsages.Cast<Oid>().Select(oid => oid.Value));

        Assert.False(Certificates.TrySign(configuration, "no request", out _, out refused));
        Assert.Contains("CERTIFICATE REQUEST", refused, StringComparison.Ordinal);
    }

    [Fact]
    public void ANodeIsIssuedForItsNamesWithItsAnchorsAndAnUnnamedOneIsRefused()
    {
        using TestFolder place = new("operate-node");

        string authority = place.Inside("authority");
        string folder = Path.Combine(place.Path, "identity", "node");
        Assert.True(
            Certificates.TryIssue(
                authority, "test cluster authority", "node", ["node.example"], folder,
                out NodeIssued? issued, out string? refused),
            refused);
        Assert.Equal(Path.Combine(folder, "node.pem"), issued.Certificate);
        Assert.Equal(Path.Combine(folder, "anchors.pem"), issued.Anchors);

        using X509Certificate2 leaf = X509Certificate2.CreateFromPemFile(
            issued.Certificate, issued.Key);
        Assert.Equal("CN=node", leaf.Subject);
        string named = leaf.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .Single().EnumerateDnsNames().Aggregate(string.Empty, (all, one) => all + one);
        Assert.Contains("node.example", named, StringComparison.Ordinal);
        Assert.Equal(
            File.ReadAllText(Path.Combine(authority, "authority.pem")),
            File.ReadAllText(issued.Anchors));

        Assert.False(Certificates.TryIssue(
            authority, "test cluster authority", " ", [], folder, out _, out string? none));
        Assert.Contains("node", none, StringComparison.Ordinal);
    }

    [Fact]
    public void AnActOnTheAuthorityCrossesAsJsonAndAnActThatIsNoneIsRefused()
    {
        using TestFolder place = new("operate-authority");

        string authority = place.Inside("authority");
        string arguments = System.Text.Json.JsonSerializer.Serialize(
            new Dictionary<string, string>
            {
                ["authority"] = authority,
                ["name"] = "test cluster authority",
            });
        Assert.True(
            Certificates.TryAuthority("set-up", arguments, out string? answer, out string? refused),
            refused);
        using System.Text.Json.JsonDocument read = System.Text.Json.JsonDocument.Parse(answer);
        Assert.Equal(
            "test cluster authority", read.RootElement.GetProperty("subject").GetString());

        Assert.False(Certificates.TryAuthority("rotate", "{}", out _, out string? none));
        Assert.Contains("no act", none, StringComparison.Ordinal);
        Assert.False(Certificates.TryAuthority("inspect", "not json", out _, out string? bad));
        Assert.Contains("JSON", bad, StringComparison.Ordinal);
    }

    [Fact]
    public void AHandEditedOperatorConfigurationIsRefusedThroughTheAbi()
    {
        using TestFolder place = new("operate-edited");

        string configuration = Authority(place.Path);
        Assert.True(Certificates.TryRequest(
            Person, place.Inside("phone"), out _, out string? written, out _));
        File.WriteAllText(
            configuration,
            File.ReadAllText(configuration).Replace(
                "lifetime = \"1h\"", "lifetime = \"876000h\"", StringComparison.Ordinal));

        Assert.False(Certificates.TrySign(
            configuration, File.ReadAllText(written), out _, out string? refused));
        Assert.Contains("changed after it was signed", refused, StringComparison.Ordinal);
    }

    // An authority made here, kept as the runtime reads one, and a node's
    // slice declaring it in [provision.operator], signed by it through
    // xmip_cluster_signed_slice_v1 in a configuration folder of its own;
    // the slice's path.
    internal static string Authority(string place)
    {
        string folder = Directory.CreateDirectory(Path.Combine(place, "config")).FullName;
        string kept = Directory.CreateDirectory(Path.Combine(folder, "authority")).FullName;
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest root = new(
            "CN=test cluster authority", key, HashAlgorithmName.SHA256);
        root.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using X509Certificate2 authority = root.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));

        File.WriteAllText(Path.Combine(kept, "authority.pem"), authority.ExportCertificatePem());
        File.WriteAllText(Path.Combine(kept, "authority.key"), key.ExportPkcs8PrivateKeyPem());

        const string Cluster = "[service]\nname = \"n\"\n\n[nodes.d.provision.operator]\n"
            + "authority = \"authority\"\nlifetime = \"1h\"\n";
        Assert.True(
            RuntimeRulesTest.Design.TrySignedSlice(
                Cluster, "d", "c", kept,
                out string? answer,
                out string? refused),
            refused);
        using System.Text.Json.JsonDocument signed = System.Text.Json.JsonDocument.Parse(answer);
        string configuration = Path.Combine(folder, "node.xmip");
        File.WriteAllText(configuration, signed.RootElement.GetProperty("text").GetString());
        return configuration;
    }
}
