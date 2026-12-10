using System.Security.Cryptography;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// A person's key kept by a keeper and never read (ADR-0034, amendment
/// 2026-10-15): the request made over it in two halves through the runtime,
/// signed by the authority a node's <c>[provision.operator]</c> names, the
/// chain kept once its leaf is shown to be the keeper's key, and presented to
/// a real operate listener with every handshake signed by the keeper — the
/// caller it proves is the person. The keeper here holds its key in memory,
/// as the platforms' keepers hold theirs out of reach; theirs are proved on
/// their platforms.
/// </summary>
public sealed class OperatorKeptTest
{
    private const string Person = "alice@example.org";

    private static readonly TestCluster s_cluster = TestCluster.Read();

    private static RuntimeCertificates Certificates => RuntimeLibrary.Rules.Certificates;

    [Fact]
    public void AKeptKeyIsTheCallerTheOperateListenerProves()
    {
        using TestAuthority authority = new("operator-kept");
        using MemoryKeeper keeper = new();
        string chain = Path.Combine(authority.Directory, "phone", "operator.pem");
        string anchors = Path.Combine(authority.Directory, "phone", "anchor.pem");
        SecureSurface tls = SecureSurface.Kept(chain, anchors, keeper);

        Assert.Contains("No certificate is kept", Opened(tls), StringComparison.Ordinal);

        OperatorKept asked = OperatorCertificate.RequestKept(Certificates, keeper, Person);
        Assert.True(asked.Ok, asked.Refused);
        Assert.True(asked.Made);
        OperatorKept renewed = OperatorCertificate.RequestKept(Certificates, keeper, Person);
        Assert.False(renewed.Made);

        Assert.True(
            Certificates.TrySign(
                authority.Kept(), asked.Request, out string? signed, out string? no),
            no);
        Assert.Equal(string.Empty, OperatorCertificate.Keep(Certificates, keeper, signed, chain));
        Assert.Contains("No anchors are kept", Opened(tls), StringComparison.Ordinal);
        Assert.Equal(
            string.Empty,
            OperatorCertificate.KeepAnchors(
                Certificates, File.ReadAllText(authority.Anchor), anchors));

        string node = $"{s_cluster.Scope}/node/{s_cluster.WithRole("sending")}";
        using ServedNode served = RemoteOperatorTest.Serve(
            authority, RemoteOperatorTest.Fixture("snapshot.xmip"));
        using RemoteOperator phone = new(served.Address, tls);
        ObjectActed refused = TestActions.Resume(phone, node, "j1", "a name");

        Assert.False(refused.Applied);
        Assert.StartsWith(
            $"REFUSED. CN={Person} may not act", refused.Said, StringComparison.Ordinal);
        Assert.True(keeper.Signed > 2, $"{keeper.Signed}");
    }

    [Fact]
    public void AChainForAnotherKeyIsNotKeptAndAKeeperThatFailsIsSaidSo()
    {
        using TestAuthority authority = new("operator-kept-refused");
        using MemoryKeeper keeper = new();
        using MemoryKeeper other = new();
        string chain = Path.Combine(authority.Directory, "operator.pem");

        OperatorKept asked = OperatorCertificate.RequestKept(Certificates, other, Person);
        Assert.True(
            Certificates.TrySign(authority.Kept(), asked.Request, out string? signed, out _));
        _ = keeper.Make(OperatorCertificate.KeptAlias);

        Assert.StartsWith(
            $"REFUSED: CN={Person} is not for the key", OperatorCertificate.Keep(
                Certificates, keeper, signed, chain), StringComparison.Ordinal);
        Assert.False(File.Exists(chain));

        Assert.Equal(
            "REFUSED: the text holds no CERTIFICATE.",
            OperatorCertificate.KeepAnchors(Certificates, "nothing", chain));

        keeper.Failing = true;
        OperatorKept failed = OperatorCertificate.RequestKept(Certificates, keeper, Person);
        Assert.Equal("FAILED: the keeper is locked", failed.Refused);

        OperatorKept named = OperatorCertificate.RequestKept(Certificates, other, "CN=alice");
        Assert.StartsWith("REFUSED: ", named.Refused, StringComparison.Ordinal);
    }

    // What a remote surface presenting `tls` says as it opens, before it asks
    // any node: the runtime reads the kept files then, and says what is not
    // kept yet. Nothing listens at the address.
    private static string Opened(SecureSurface tls)
    {
        using RemoteOperator remote = new("127.0.0.1:9", tls);
        return remote.Source;
    }

    // A keeper whose key is held in memory and never handed out.
    private sealed class MemoryKeeper : IOperatorKeeper, IDisposable
    {
        private ECDsa? _key;

        public string Name => "memory";

        public bool Failing { get; set; }

        public int Signed { get; private set; }

        public bool Holds(string alias) => _key is not null;

        public byte[] Make(string alias)
        {
            _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return PublicKey(alias);
        }

        public byte[] PublicKey(string alias)
        {
            return Held().ExportSubjectPublicKeyInfo();
        }

        public byte[] Sign(string alias, byte[] message)
        {
            Signed++;
            return Held().SignData(
                message, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }

        public void Forget(string alias)
        {
            _key?.Dispose();
            _key = null;
        }

        public void Dispose() => Forget(OperatorCertificate.KeptAlias);

        private ECDsa Held()
        {
            return Failing
                ? throw new InvalidOperationException("the keeper is locked")
                : _key ?? throw new InvalidOperationException("no key is kept");
        }
    }
}
