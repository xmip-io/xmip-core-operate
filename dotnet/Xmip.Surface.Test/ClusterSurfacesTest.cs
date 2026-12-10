using Microsoft.Extensions.Configuration;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// One face over more than one cluster (ADR-0052, amendment 2026-09-20). Each
/// cluster keeps its own surface and its own scope tree; the set names them,
/// hands out the one asked for, refuses two that claim one cluster, and keeps
/// the name of a roll that ended.
/// </summary>
public sealed class ClusterSurfacesTest
{
    private static readonly TestCluster Cluster = TestCluster.Read();

    /// <summary>The test cluster's name, which the cluster fixture publishes.</summary>
    private static readonly string First = Cluster.Name;

    /// <summary>The second fixture's cluster, read from what it publishes.</summary>
    private static readonly string Second =
        new SnapshotOperator(Fixture("cluster-cl2.xmip")).Run().Cluster;

    private static string Fixture(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, "Fixture", name);
    }

    /// <summary>The second fixture is the second test cluster's (ADR-0056,
    /// amendment 2026-10-03): its <c>[run]</c> names the cluster
    /// <see cref="TestCluster.ReadOther"/> reads and only nodes that cluster
    /// configures.</summary>
    [Fact]
    public void TheSecondFixtureIsTheSecondTestClustersOwn()
    {
        TestCluster other = TestCluster.ReadOther();
        RunHeader run = new SnapshotOperator(Fixture("cluster-cl2.xmip")).Run();

        Assert.Equal(other.Name, run.Cluster);
        Assert.NotEmpty(run.Nodes);
        Assert.All(run.Nodes, node => Assert.Contains(node, other.Nodes));
    }

    [Fact]
    public void TwoSnapshotsAreTwoClustersEachWithItsOwnTree()
    {
        using ClusterSurfaces held = ClusterSurfaces.Over(
            [new SnapshotOperator(Fixture("cluster.xmip")),
             new SnapshotOperator(Fixture("cluster-cl2.xmip"))]);

        Assert.NotEqual(First, Second);
        Assert.Equal([First, Second], held.Clusters);
        Assert.True(held.Several);
        Assert.Equal(2, held.Count);
        Assert.Equal($"2 clusters — {First}, {Second}", held.Source);

        // Each answers its own root and nothing else: a cluster is a whole
        // scope tree, and neither can see into the other.
        Assert.Contains(
            held.For(First).Health(ScopeTree.Root),
            record => record.Scope.StartsWith($"{Cluster.Scope}/", StringComparison.Ordinal));
        Assert.DoesNotContain(
            held.For(First).Health(ScopeTree.Root),
            record => record.Scope.StartsWith(
                $"{ScopeTree.Root}{Second}/", StringComparison.Ordinal));
        Assert.Equal(Second, held.For(Second).Run().Cluster);
        Assert.Equal("harsh", held.For(Second).Run().Stress);
    }

    [Fact]
    public void NothingIsAddedTogetherAcrossClusters()
    {
        // A rollup or a sum over several clusters would be a figure at a scope
        // that is in no tree (ADR-0052, amendment 2026-09-19). The set has no
        // such call; each cluster's figures are its own.
        using ClusterSurfaces held = ClusterSurfaces.Over(
            [new SnapshotOperator(Fixture("cluster.xmip")),
             new SnapshotOperator(Fixture("cluster-cl2.xmip"))]);

        Assert.Equal(6UL, held.For(First).Figures(ScopeTree.Root).Streams);
        Assert.Equal(2UL, held.For(Second).Figures(ScopeTree.Root).Streams);
    }

    [Fact]
    public void OneSnapshotIsASetOfOneAndShowsNoChooser()
    {
        using ClusterSurfaces held =
            ClusterSurfaces.Over(new SnapshotOperator(Fixture("cluster.xmip")));

        Assert.Equal([First], held.Clusters);
        Assert.False(held.Several);
        Assert.Same(held.First, held.For(null));
        Assert.Same(held.First, held.For(Second));
        Assert.False(held.Holds(Second));
        Assert.True(held.Holds(First));
        Assert.Equal(held.First.Source, held.Source);
    }

    [Fact]
    public void ARollThatEndsKeepsItsNameAndSaysItHasStoppedPublishing()
    {
        // A roll ends while an operator is reading it. The name stays in the
        // chooser — a cluster that vanished under the hand would be worse —
        // and the surface behind it answers nothing, said so.
        using TestFolder area = new("clusters");
        string ending = area.Inside($"{Second}-snapshot.xmip");
        File.Copy(Fixture("cluster-cl2.xmip"), ending);

        using ClusterSurfaces held = ClusterSurfaces.Over(
            [new SnapshotOperator(Fixture("cluster.xmip")), new SnapshotOperator(ending)]);

        Assert.Equal([First, Second], held.Clusters);
        Assert.True(held.Publishing(Second));

        File.Delete(ending);

        Assert.Equal([First, Second], held.Clusters);
        Assert.False(held.Publishing(Second));
        Assert.True(held.Publishing(First));
        Assert.Empty(held.For(Second).Health(ScopeTree.Root));
        Assert.Contains(
            "no file at", held.For(Second).Source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TwoSurfacesNamingOneClusterAreRefused()
    {
        // Start-XmipTest refuses a cluster already rolling (ADR-0052,
        // amendment 2026-09-19); a face that held two of one name could not
        // say which it was showing, so it refuses for the same reason.
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(
            () => ClusterSurfaces.Over(
                [new SnapshotOperator(Fixture("cluster.xmip")),
                 new SnapshotOperator(Fixture("cluster.xmip"))]));

        Assert.StartsWith("REFUSED.", refused.Message, StringComparison.Ordinal);
        Assert.Contains($"cluster {First}", refused.Message, StringComparison.Ordinal);
        Assert.Contains("A cluster rolls once", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoSurfacesThatNameNoClusterAreRefusedToo()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(
            () => ClusterSurfaces.Over(
                [new SnapshotOperator(Fixture("snapshot.xmip")),
                 new SnapshotOperator(Fixture("snapshot.xmip"))]));

        Assert.Contains("name no cluster", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NoSurfaceAtAllIsRefused()
    {
        ArgumentException refused = Assert.Throws<ArgumentException>(
            () => ClusterSurfaces.Over([]));

        Assert.StartsWith("REFUSED.", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AClusterIsNamedByItsPublisherAndNeverByItsFileName()
    {
        // [run].cluster where the publisher says one; else the one first
        // segment every published scope shares. The node fixture has two —
        // its receiving and its sending node — so it names no cluster at all.
        Assert.Equal(First, ClusterSurfaces.NameOf(new SnapshotOperator(Fixture("cluster.xmip"))));
        Assert.Equal(
            string.Empty, ClusterSurfaces.NameOf(new SnapshotOperator(Fixture("snapshot.xmip"))));

        DateTimeOffset seen = DateTimeOffset.UtcNow;
        string receiving = $"{Cluster.Scope}/node/{Cluster.WithRole("receiving")}";
        string sending = $"{Cluster.Scope}/node/{Cluster.WithRole("sending")}";
        Assert.Equal(First, ClusterSurfaces.NameOf(new OneTree(
            new HealthRecord($"{receiving}/ReceiveLocation/a", HealthState.Fine, 0, "", seen),
            new HealthRecord($"{sending}/SendPort/b", HealthState.Fine, 0, "", seen))));
    }

    [Fact]
    public void ADocumentNamingOneSnapshotIsASetOfOneReadAtItsPath()
    {
        // Several clusters are named by Clusters alone (ClusterListTest); a
        // snapshot is one path, one cluster (ADR-0052, amendment 2026-11-13).
        using Papers one = new("""
            [Xmip]
            Surface = "snapshot"
            Snapshot = "Fixture/cluster.xmip"
            """);

        Assert.Equal(["Fixture/cluster.xmip"], SurfaceChoice.Places(one.Configuration));
        // What a host declares it reads names the snapshot, as both hosts
        // declare it (ADR-0028, amendment 2026-11-21).
        Assert.Equal("Fixture/cluster.xmip", SurfaceChoice.Declared(one.Configuration));

        using ClusterSurfaces held =
            SurfaceChoice.OpenAll(one.Configuration, AppContext.BaseDirectory);

        Assert.Equal([First], held.Clusters);
    }

    [Fact]
    public void ADocumentNamingNoClustersIsASetOfOne()
    {
        using Papers local = new("""
            [Xmip]
            Surface = "local"
            Local = "xmip-nobody-listens-here"
            """);

        using ClusterSurfaces held = SurfaceChoice.OpenAll(local.Configuration, local.Directory);

        Assert.False(held.Several);
        Assert.IsType<LocalOperator>(held.First);
    }

    /// <summary>A surface over records and nothing else, for naming alone.</summary>
    private sealed class OneTree(params HealthRecord[] records) : IOperatorSurface
    {
        public string Source => "test";

        public IReadOnlyList<HealthRecord> Health(string scope)
        {
            return records;
        }

        public MeasurementRecord? Measure(string scope, Counted counted)
        {
            return null;
        }

        public string PauseScope(string scope, string who, HeldCaller? caller)
        {
            return "no";
        }

        public string ResumeScope(string scope, HeldCaller? caller)
        {
            return "no";
        }
    }

    /// <summary>A host's TOML document in a directory of its own.</summary>
    private sealed class Papers : IDisposable
    {
        private readonly TestFolder folder = new("cluster-set");

        public Papers(string toml)
        {
            string file = folder.Inside("gui.toml");
            File.WriteAllText(file, toml);
            Configuration = TomlDocument.Read(file);
        }

        public string Directory => folder.Path;

        public IConfigurationRoot Configuration { get; }

        public void Dispose()
        {
            (Configuration as IDisposable)?.Dispose();
            folder.Dispose();
        }
    }
}
