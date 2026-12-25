using Microsoft.Extensions.Configuration;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// A host names one surface per cluster, each of its own kind (the design
/// approved 2026-11-12, section 3.4): one cluster local at its monitoring
/// node, another a snapshot. Each is opened by the one rule a single surface
/// is, refused in its own keys, and a surface that has published nothing yet
/// — a node not answering when the host starts — is named by its first
/// publication rather than refused or left nameless.
/// </summary>
public sealed class ClusterListTest
{
    private static readonly TestCluster s_fixture = TestCluster.Read();

    private static readonly TestCluster s_cluster = TestCluster.Read();

    private static readonly string s_second =
        new SnapshotOperator(Fixture("cluster-cl2.xmip")).Run().Cluster;

    [Fact]
    public void AnUnavailableClusterKeepsItsConfiguredIdentityAndSourceFile()
    {
        using TestFolder folder = new("offline-cluster-source");
        string path = folder.Inside("Full cluster.xmip");
        File.WriteAllText(path, s_fixture.ReceivingFile("Offline"));
        using Papers papers = new($$"""
            [Xmip]
            Surface = "snapshot"
            Snapshot = "{{Escaped(folder.Inside("no-publication.xmip"))}}"
            ClusterConfiguration = "{{Escaped(path)}}"
            """);
        using ClusterSurfaces held = SurfaceChoice.OpenAll(papers.Configuration, papers.Directory);
        Assert.Equal(["Offline"], held.Clusters);
        Assert.Equal(path, held.ConfigurationFile("Offline"));
        Assert.False(held.Publishing("Offline"));
        Assert.Equal($"Cluster: Full cluster.xmip, {path}",
            held.Named("Offline").SelectionTitle);
    }

    [Fact]
    public void AViewerNeverFallsBackToAnotherClusterForAnExplicitTarget()
    {
        using SnapshotOperator source = new(Fixture("cluster.xmip"));
        using ClusterSurfaces host = ClusterSurfaces.Over(source);
        using RoleContext viewer = new(Role.Developer, RoleAssignment.ProcessCaller());
        using ClusterSurfaces session = host.Session().ForViewer(viewer);
        Assert.NotEmpty(session.First.Published());
        Assert.Empty(session.For("unavailable").Published());
        Assert.Empty(session.Showing("unavailable"));
        Assert.Equal(s_cluster.Name, session.Showing(null));
    }

    [Fact]
    public void ASessionWithoutAGrantCannotReadTheSharedHostPublication()
    {
        using SnapshotOperator source = new(Fixture("cluster.xmip"));
        using ClusterSurfaces host = ClusterSurfaces.Over(source);
        using RoleContext unknown = new(Role.None, null, installed: true);
        using ClusterSurfaces session = host.Session().ForViewer(unknown);
        Assert.Empty(session.Clusters);
        Assert.Empty(session.First.Published());
        Assert.False(session.Holds(s_cluster.Name));
        Assert.Single(host.Clusters);
    }

    [Fact]
    public void ClusterNamesKeepTheirOwnAssociatedConfigurationFilenames()
    {
        using Papers papers = new($$"""
            [Xmip]
            [[Xmip.Clusters]]
            Surface = "snapshot"
            Snapshot = "{{Escaped(Fixture("cluster.xmip"))}}"
            ClusterConfiguration = "profiles/First cluster.xmip"
            [[Xmip.Clusters]]
            Surface = "snapshot"
            Snapshot = "{{Escaped(Fixture("cluster-cl2.xmip"))}}"
            ClusterConfiguration = "profiles/Second cluster.xmip"
            """);
        using ClusterSurfaces held = SurfaceChoice.OpenAll(papers.Configuration, papers.Directory);

        Assert.Equal($"Cluster: First cluster.xmip, "
            + Path.Combine(papers.Directory, "profiles", "First cluster.xmip"),
            held.Named(s_cluster.Name).SelectionTitle);
        Assert.Equal($"Cluster: Second cluster.xmip, "
            + Path.Combine(papers.Directory, "profiles", "Second cluster.xmip"),
            held.Named(s_second).SelectionTitle);
    }

    [Fact]
    public void ASingleClusterIsFollowedBeforeAnyViewSubscribes()
    {
        using ServedNode served = LocalOperatorTest.Serve(SnapshotReadCostTest.Publication(1));
        using Papers papers = new($"""
            [Xmip]
            Surface = "local"
            Local = "{Escaped(served.Address)}"
            """);
        using ClusterSurfaces held = SurfaceChoice.OpenAll(papers.Configuration, papers.Directory);

        served.Dispose();
        // Source never fetches a publication. It can observe this loss only
        // if opening the single-cluster host started its background follow.
        Assert.True(
            SpinWait.SpinUntil(
                () => held.Source.Contains("unreachable", StringComparison.Ordinal),
                TimeSpan.FromSeconds(5)),
            held.Source);
    }

    [Fact]
    public void ADocumentNamesOneSurfacePerClusterEachOfItsOwnKind()
    {
        string endpoint = TestEndpoint.Named("nobody");
        using Papers papers = new($"""
            [Xmip]

            [[Xmip.Clusters]]
            Surface = "local"
            Local = "{endpoint}"

            [[Xmip.Clusters]]
            Surface = "snapshot"
            Snapshot = "{Escaped(Fixture("cluster.xmip"))}"
            """);

        Assert.Equal(
            [endpoint, Fixture("cluster.xmip")], SurfaceChoice.Places(papers.Configuration));
        Assert.Equal(
            $"{endpoint}, {Fixture("cluster.xmip")}", SurfaceChoice.Declared(papers.Configuration));

        using ClusterSurfaces held = SurfaceChoice.OpenAll(papers.Configuration, papers.Directory);

        // The local node answers nothing, so it names nothing yet and is
        // refused with nothing; the snapshot names its cluster.
        Assert.Equal(2, held.Count);
        Assert.Equal([string.Empty, s_cluster.Name], held.Clusters);
        Assert.IsType<LocalOperator>(held.For(string.Empty));
        Assert.IsType<SnapshotOperator>(held.For(s_cluster.Name));
    }

    [Fact]
    public void TheListWinsOverTheSurfaceTheShippedDocumentNames()
    {
        using Papers papers = new($$"""
            [Xmip]
            Surface = "local"
            Clusters = [
              { Surface = "snapshot", Snapshot = "{{Escaped(Fixture("cluster.xmip"))}}" },
              { Surface = "snapshot", Snapshot = "{{Escaped(Fixture("cluster-cl2.xmip"))}}" },
            ]
            """);

        using ClusterSurfaces held = SurfaceChoice.OpenAll(papers.Configuration, papers.Directory);

        Assert.Equal([s_cluster.Name, s_second], held.Clusters);

        // A command and the prompt read one publication: the first named.
        IOperatorSurface first = SurfaceChoice.Stated(
            SurfaceLine.None, papers.Configuration, papers.Directory, papers.Directory);
        Assert.Equal(Fixture("cluster.xmip"), Assert.IsType<SnapshotOperator>(first).Path);
    }

    [Fact]
    public void AClusterTheListCannotOpenIsRefusedInItsOwnKeys()
    {
        using Papers papers = new($"""
            [Xmip]
            [[Xmip.Clusters]]
            Surface = "snapshot"
            Snapshot = "{Escaped(Fixture("cluster.xmip"))}"

            [[Xmip.Clusters]]
            Surface = "snapshot"
            """);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(
            () => SurfaceChoice.OpenAll(papers.Configuration, papers.Directory));

        Assert.Equal(
            "Xmip:Clusters:1:Surface is \"snapshot\" and Xmip:Clusters:1:Snapshot names no file",
            refused.Message);
    }

    [Fact]
    public void ASurfaceThatHasPublishedNothingYetIsNamedByItsFirstPublication()
    {
        using TestFolder area = new("cluster-list");
        string later = area.Inside("later.xmip");

#pragma warning disable CA2000 // The set owns its surfaces and disposes them with itself
        using ClusterSurfaces held = ClusterSurfaces.Over(
            [new SnapshotOperator(later), new SnapshotOperator(Fixture("cluster.xmip"))]);
#pragma warning restore CA2000

        Assert.Equal([string.Empty, s_cluster.Name], held.Clusters);
        Assert.False(held.Publishing(string.Empty));

        File.Copy(Fixture("cluster-cl2.xmip"), later);

        Assert.Equal([s_second, s_cluster.Name], held.Clusters);
        Assert.True(held.Publishing(s_second));
        Assert.Equal(s_second, held.For(s_second).Run().Cluster);
    }

    [Fact]
    public void TwoSurfacesThatHavePublishedNothingYetAreNotRefused()
    {
        using TestFolder folder = new("cluster-list");
        string area = folder.Inside("nothing-yet");

#pragma warning disable CA2000 // The set owns its surfaces and disposes them with itself
        using ClusterSurfaces held = ClusterSurfaces.Over(
            [new SnapshotOperator(Path.Combine(area, "a.xmip")),
             new SnapshotOperator(Path.Combine(area, "b.xmip"))]);
#pragma warning restore CA2000

        Assert.Equal([string.Empty, string.Empty], held.Clusters);
    }

    [Fact]
    public void ALaterNameAnotherClusterHoldsIsNotTakenTwice()
    {
        using TestFolder area = new("cluster-list");
        string later = area.Inside("later.xmip");

#pragma warning disable CA2000 // The set owns its surfaces and disposes them with itself
        using ClusterSurfaces held = ClusterSurfaces.Over(
            [new SnapshotOperator(Fixture("cluster.xmip")), new SnapshotOperator(later)]);
#pragma warning restore CA2000

        File.Copy(Fixture("cluster.xmip"), later);

        Assert.Equal([s_cluster.Name, string.Empty], held.Clusters);
    }

    private static string Fixture(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, "Fixture", name);
    }

    // A path written into a TOML basic string.
    private static string Escaped(string path)
    {
        return path.Replace("\\", "\\\\", StringComparison.Ordinal);
    }

    /// <summary>A host's TOML document in a directory of its own.</summary>
    private sealed class Papers : IDisposable
    {
        private readonly TestFolder _folder = new("cluster-list");

        public Papers(string toml)
        {
            string file = _folder.Inside("gui.toml");
            File.WriteAllText(file, toml);
            Configuration = TomlDocument.Read(file);
        }

        public string Directory => _folder.Path;

        public IConfigurationRoot Configuration { get; }

        public void Dispose()
        {
            (Configuration as IDisposable)?.Dispose();
            _folder.Dispose();
        }
    }
}
