using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The surface over a node on another machine (ADR-0014, amendment
/// 2026-10-12), proved against a real operate listener on a loopback port,
/// served by the runtime this estate built, over gRPC inside Xmip's mutual
/// TLS with certificates a test authority issued: it answers what the node
/// publishes, it is told when that advances and how fast, a node that is not
/// there or is lost is said so, an act is the certificate's and is admitted
/// by the role the node grants it, and a certificate the other end's anchors
/// do not reach is refused (ADR-0063).
/// </summary>
public sealed class RemoteOperatorTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    [Fact]
    public void SaysWhatTheNodesRunWasStartedWith()
    {
        using TestAuthority authority = new("run");
        using ServedNode served = Serve(authority, Fixture("cluster.xmip"));
        using RemoteOperator remote = Remote(authority, served.Address);
        using SnapshotOperator snapshot = new(FixturePath("cluster.xmip"));
        IOperatorSurface local = snapshot;
        string receiver = s_cluster.WithRole("receiving");
        string processor = s_cluster.WithRole("work-processing");

        Assert.True(remote.Connect(), remote.Reason);
        Assert.Equal(
            $"RoundTrip · {s_cluster.Name} · nodes {receiver}=receiving "
            + $"{processor}=work-processing+sending {s_cluster.WithRole("sending")}=sending · "
            + $"Node capabilities {receiver}=online · realistic",
            remote.Run().Line());
        Assert.Equal(
            ["work-processing", "sending"], ((IOperatorSurface)remote).Capability(processor).Roles);
        Assert.Equal(
            local.Topology().Nodes.Select(node => node.Kind),
            remote.Topology().Nodes.Select(node => node.Kind));

        // Where its cluster runs, the capability a view reads to say whose
        // audit it shows, never the surface's kind (ADR-0052, amendment
        // 2026-12-09); a snapshot read here says none.
        Assert.Equal(
            $"the cluster in view is read from {served.Address}, another machine",
            ((IOperatorSurface)remote).Elsewhere);
        Assert.Equal(string.Empty, local.Elsewhere);
    }

    [Fact]
    public async Task AnswersWhatTheNodePublishesAndIsToldWhenItAdvances()
    {
        using TestAuthority authority = new("follow");
        string published = Fixture("snapshot.xmip");
        using ServedNode served = Serve(authority, published);
        using RemoteOperator remoteNode = Remote(authority, served.Address);
        IOperatorSurface remote = remoteNode;
        using SnapshotOperator snapshot = new(FixturePath("snapshot.xmip"));
        IOperatorSurface local = snapshot;

        Assert.True(remoteNode.Connect(), remoteNode.Reason);
        Assert.Equal($"REMOTE — {served.Address}", remote.Source);
        Assert.Equal(local.Health(ScopeTree.Root), remote.Health(ScopeTree.Root));
        Assert.Equal(
            local.Figures(ScopeTree.Root) with { Observed = null },
            remote.Figures(ScopeTree.Root) with { Observed = null });

        using CancellationTokenSource patience = new(TimeSpan.FromSeconds(30));
        await using IAsyncEnumerator<SurfaceChange> feed =
            remote.WatchAsync(patience.Token).GetAsyncEnumerator(patience.Token);

        Assert.True(await feed.MoveNextAsync().ConfigureAwait(true));
        Assert.True(await feed.MoveNextAsync().ConfigureAwait(true));
        ulong first = feed.Current.Revision;

        // Told, not asked: the node posts its next publication and the
        // follow is told, measured from the post to the notice in hand.
        List<double> took = [];

        for (int round = 1; round <= 50; round++)
        {
            Stopwatch posted = Stopwatch.StartNew();
            served.Post(published + $"\n# round {round}\n");
            Assert.True(await feed.MoveNextAsync().ConfigureAwait(true));
            took.Add(posted.Elapsed.TotalMilliseconds);
            Assert.Equal(first + (ulong)round, feed.Current.Revision);
        }

        took.Sort();
        Console.WriteLine(
            $"a remote follow told over loopback: median {took[took.Count / 2]:F3} ms, "
            + $"worst {took[^1]:F3} ms");
        Assert.Equal(local.Health(ScopeTree.Root), remote.Health(ScopeTree.Root));
    }

    [Fact]
    public void ANodeThatIsNotThereIsSaidSo()
    {
        using TestAuthority authority = new("absent");
        string address = FreeAddress();
        using RemoteOperator remote = Remote(authority, address);

        Assert.False(remote.Connect());
        Assert.StartsWith($"REMOTE — {address} unreachable: ", remote.Source,
            StringComparison.Ordinal);
        Assert.Empty(remote.Health(ScopeTree.Root));
        Assert.Null(remote.Measure(ScopeTree.Root, Counted.Streams));
    }

    [Fact]
    public async Task ANodeLostIsToldAndItsLastPublicationIsNotAnsweredAsCurrent()
    {
        using TestAuthority authority = new("lost");
        using ServedNode served = Serve(authority, Fixture("snapshot.xmip"));
        using RemoteOperator remote = Remote(authority, served.Address);
        IOperatorSurface surface = remote;
        using CancellationTokenSource patience = new(TimeSpan.FromSeconds(30));
        await using IAsyncEnumerator<SurfaceChange> feed =
            surface.WatchAsync(patience.Token).GetAsyncEnumerator(patience.Token);

        Assert.Equal($"REMOTE — {served.Address}", await Next(feed, Reached).ConfigureAwait(true));
        Assert.NotEmpty(surface.Health(ScopeTree.Root));

        served.Dispose();

        string lost = await Next(feed, source => !Reached(source)).ConfigureAwait(true);
        Assert.Contains(" unreachable: ", lost, StringComparison.Ordinal);
        Assert.Empty(surface.Health(ScopeTree.Root));
    }

    [Fact]
    public void AnActIsTheCertificatesAndIsAdmittedByTheNodesRole()
    {
        using TestAuthority authority = new("act");
        string node = $"{s_cluster.Scope}/node/{s_cluster.WithRole("sending")}";

        using (ServedNode observed = Serve(authority, Fixture("snapshot.xmip")))
        using (RemoteOperator remote = Remote(authority, observed.Address))
        {
            ObjectActed refused = TestActions.Resume(remote, node, "j1", "a name");
            Assert.False(refused.Applied);
            Assert.StartsWith("REFUSED. CN=xmip-client may not act", refused.Said,
                StringComparison.Ordinal);
            Assert.DoesNotContain("a name", refused.Said, StringComparison.Ordinal);
        }

        using ServedNode operated = Serve(authority, Fixture("snapshot.xmip"), operating: true);
        using RemoteOperator acting = Remote(authority, operated.Address);
        ObjectActed taken = TestActions.Resume(acting, node, "j1", "a name");
        Assert.False(taken.Applied);
        Assert.Equal(Acted.Refused, taken.Outcome);
        // A listener a program hosts is the door of no node: it carries no
        // act to a node that does not run in its process (ADR-0014,
        // amendment 2026-11-13).
        Assert.StartsWith(
            $"REFUSED: no node at {node} runs in this process, and this node declares no "
            + "operational role",
            taken.Said,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ACertificateEitherEndDoesNotTrustIsRefused()
    {
        using TestAuthority authority = new("node");
        using TestAuthority stranger = new("stranger");
        using ServedNode served = Serve(authority, Fixture("snapshot.xmip"));

        (string certificate, string key) = stranger.Client();
        using RemoteOperator untrusted = new(
            served.Address, SecureSurface.Load(certificate, key, authority.Anchor));
        Assert.False(untrusted.Connect());

        (certificate, key) = authority.Client();
        using RemoteOperator distrusting = new(
            served.Address, SecureSurface.Load(certificate, key, stranger.Anchor));
        Assert.False(distrusting.Connect());
        Assert.Contains(" unreachable: ", distrusting.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void NoCertificateAndNoOperateAddressAreRefusedInWords()
    {
        using TestAuthority authority = new("words");

        using RemoteOperator bare = new(
            "127.0.0.1:9", SecureSurface.Load(null, null, authority.Anchor));
        Assert.False(bare.Connect());
        Assert.Contains("presents a certificate", bare.Reason, StringComparison.Ordinal);

        using RemoteOperator url = Remote(authority, "https://host:5443");
        Assert.False(url.Connect());
        Assert.Contains("is no operate address", url.Reason, StringComparison.Ordinal);
        Assert.NotNull(RemoteOperator.Refusal(" "));
        Assert.Null(RemoteOperator.Refusal("node1:7401"));
    }

    private static string FixturePath(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, "Fixture", name);
    }

    internal static string Fixture(string name)
    {
        return File.ReadAllText(FixturePath(name));
    }

    /// <summary>An operate listener on a loopback port, served by the runtime
    /// with the authority's server certificate, answering
    /// <paramref name="publication"/>, the authority's client,
    /// <c>CN=xmip-client</c>, listed an Observer, or an Operator where
    /// <paramref name="operating"/>; any other caller holds no role.</summary>
    internal static ServedNode Serve(
        TestAuthority authority, string publication, bool operating = false)
    {
        (string certificate, string key) = authority.Server();
        string[] client = ["CN=xmip-client"];
        using PinnedSecret pinned = PinnedSecret.Read(key);
        if (!RuntimeLibrary.Rules.Remotes.TryServe(
            "127.0.0.1:0", File.ReadAllText(certificate), pinned.Utf8,
            File.ReadAllText(authority.Anchor), operating ? [] : client, operating ? client : [],
            [], "remote-operator-test", out ServedNode? served, out string? reason))
        {
            throw new InvalidOperationException(reason);
        }

        served.Post(publication);
        return served;
    }

    private static RemoteOperator Remote(TestAuthority authority, string address)
    {
        (string certificate, string key) = authority.Client();
        return new RemoteOperator(address, SecureSurface.Load(certificate, key, authority.Anchor));
    }

    /// <summary>A loopback address nothing serves.</summary>
    private static string FreeAddress()
    {
        using TcpListener probe = new(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return $"127.0.0.1:{port}";
    }

    private static bool Reached(string source)
    {
        return !source.Contains(" unreachable: ", StringComparison.Ordinal);
    }

    /// <summary>The source of the next notice that <paramref name="wanted"/>
    /// takes, skipping the others.</summary>
    private static async Task<string> Next(
        IAsyncEnumerator<SurfaceChange> feed, Func<string, bool> wanted)
    {
        while (await feed.MoveNextAsync().ConfigureAwait(true))
        {
            if (wanted(feed.Current.Source))
            {
                return feed.Current.Source;
            }
        }

        throw new InvalidOperationException("the feed ended");
    }
}
