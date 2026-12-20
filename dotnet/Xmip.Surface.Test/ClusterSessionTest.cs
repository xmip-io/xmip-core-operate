namespace Xmip.Surface.Test;

/// <summary>Session-local configurations never close another browser or its publishers.</summary>
public sealed class ClusterSessionTest
{
    private static readonly TestCluster s_fixture = TestCluster.Read();

    private static readonly string s_text = s_fixture.ReceivingFile("Loaded");

    [Fact]
    public void LoadCloseReopenAndCloseLastPreserveTheSourceAndOtherSessions()
    {
        using TestFolder folder = new("cluster-session");
        string path = folder.Inside("Long source name.xmip");
        File.WriteAllText(path, s_text);
        using ClusterSurfaces sources = Sources();
        using ClusterSurfaces first = sources.Session();
        using ClusterSurfaces second = sources.Session();
        foreach (string cluster in first.Clusters.ToArray())
        {
            first.Close(cluster);
        }

        Assert.Equal(0, first.Count);
        Assert.Empty(first.Showing(null));
        Assert.Equal(1, second.Count);
        Assert.Equal(1, sources.Count);
        Assert.Contains("No cluster loaded", first.First.Source, StringComparison.Ordinal);
        Assert.Equal("Loaded", first.LoadConfiguration(s_text, Path.GetFileName(path), path));
        Assert.Equal(["Loaded"], first.Clusters);
        Assert.Equal(path, first.ConfigurationFile("Loaded"));
        Assert.Equal(s_text, first.ConfigurationText("Loaded"));
        Assert.False(first.Publishing("Loaded"));
        Assert.True(first.ConfigurationOnly("Loaded"));
        Assert.Empty(first.For("Loaded").Health(ScopeTree.Root));
        first.LoadConfiguration(s_text, Path.GetFileName(path), path);
        Assert.Equal(1, first.Count);
        Assert.Throws<ArgumentException>(() =>
            first.LoadConfiguration(s_text, "Other file.xmip"));
        first.Close("Loaded");
        Assert.Equal(0, first.Count);
        Assert.Equal(s_text, File.ReadAllText(path));
        first.LoadConfiguration(s_text, Path.GetFileName(path), path);
        Assert.Equal("Loaded", first.Showing(null));
        Assert.Equal(1, second.Count);
    }

    [Fact]
    public void InvalidLoadsLeaveTheCurrentSelectionUntouched()
    {
        using ClusterSurfaces sources = Sources();
        string[] before = [.. sources.Clusters];
        Assert.Throws<ArgumentException>(() => sources.LoadConfiguration("not toml", "Bad.xmip"));
        Assert.Throws<ArgumentException>(() => sources.LoadConfiguration("[node]", "Slice.xmip"));
        Assert.Equal(before, sources.Clusters);
    }

    private static ClusterSurfaces Sources()
    {
#pragma warning disable CA2000 // The returned set owns this snapshot surface.
        return ClusterSurfaces.Over(new SnapshotOperator(
            Path.Combine(AppContext.BaseDirectory, "Fixture", "cluster.xmip")));
#pragma warning restore CA2000
    }
}
