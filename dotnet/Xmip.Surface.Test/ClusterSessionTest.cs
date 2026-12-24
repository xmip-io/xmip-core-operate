namespace Xmip.Surface.Test;

/// <summary>Session-local configurations never close another browser or its publishers.</summary>
public sealed class ClusterSessionTest
{
    private static readonly TestCluster s_fixture = TestCluster.Read();

    private static readonly string s_text = s_fixture.ReceivingFile("Loaded");

    [Fact]
    public void TabChangesCanBeUndoneAndRedoneWithoutRevertingTheSourceFile()
    {
        using ClusterSurfaces session = Sources();
        string original = session.Showing(null);
        session.LoadConfiguration(s_text, "Another.xmip", selected: original);
        session.Close("Loaded");
        Assert.Equal("Loaded", session.Undo(original));
        Assert.Equal(original, session.Undo("Loaded"));
        Assert.False(session.CanUndo);
        Assert.Equal("Loaded", session.Redo(original));
        Assert.Equal(original, session.Redo("Loaded"));
        Assert.False(session.CanRedo);
        session.Undo(original);
        session.Close(original, "Loaded");
        Assert.False(session.CanRedo);
        Assert.Equal(["Loaded"], session.Clusters);
    }

    [Fact]
    public void TheFirstLoadedFileBecomesTheDefaultOverAnUnnamedStartupSource()
    {
        using TestFolder folder = new("cluster-session");
#pragma warning disable CA2000 // The set owns its snapshot.
        using ClusterSurfaces session = ClusterSurfaces.Over(
            new SnapshotOperator(folder.Inside("missing.xmip")));
#pragma warning restore CA2000
        session.LoadConfiguration(s_text, "Example.xmip");
        Assert.Equal(["Loaded"], session.Clusters);
        Assert.Equal("Loaded", session.Showing(null));
        Assert.Equal(s_text, session.ConfigurationText(null));
        session.Close("Loaded");
        Assert.Empty(session.Showing(null));
    }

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
