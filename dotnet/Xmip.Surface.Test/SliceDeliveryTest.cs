
namespace Xmip.Surface.Test;

/// <summary>
/// Saving the cluster's <c>cluster.xmip</c> slices it into each node's document
/// and ships each where it can go (ADR-0031, amendment 2026-10-05). Every
/// slice is the runtime's one slicing; the node this desktop starts is
/// shipped by being written where it starts from, and another node's slice
/// is written and said not shipped, since no Xmip path puts a file on
/// another node.
/// </summary>
public sealed class SliceDeliveryTest : IDisposable
{
    private readonly RoleContext _publisher =
        new(Role.Developer, RoleAssignment.ProcessCaller()) { Isolated = true };
    private readonly TestFolder _directory = new("slice-delivery");

    /// <summary>A delivered file's text above its signature: the slice the
    /// cluster's authority signed (ADR-0031, amendment 2026-11-06).</summary>
    private static string Unsigned(string file)
    {
        int signature = file.IndexOf("\n[signature]\n", StringComparison.Ordinal);
        Assert.True(signature >= 0, "the file is signed");
        return file[..(signature + 1)];
    }

    [Fact]
    public void EachNodeIsSlicedTheNodeStartedHereShippedAndAnotherNot()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        string here = Estate.Cluster.Nodes[0];
        string there = Estate.Cluster.Nodes[1];
        SliceDelivery delivery =
            new(cluster.Path, _directory.Inside("slices"), here, _directory.Inside("kept"));

        IReadOnlyList<NodeDelivery> delivered = delivery.Deliver(cluster, _publisher);

        Assert.Equal([here, there], delivered.Select(node => node.Node));

        NodeDelivery shipped = delivered[0];
        string placed = Assert.IsType<SliceShipped>(shipped.Outcome.Value).Path;
        Assert.Equal(delivery.PathOf(here), placed);
        Assert.True(NodeSlice.TrySlice(
            cluster.Text, here, out IReadOnlyList<NodeSlice> slice, out string why), why);
        Assert.Equal(slice[0].Text, Unsigned(File.ReadAllText(placed)));
        Assert.True(File.Exists(Path.Combine(
            Path.GetDirectoryName(placed)!,
            SliceDelivery.AuthorityFolder,
            SliceDelivery.AuthorityCertificate)));

        // Signed by the authority in the folder named, made there; none is
        // made beside the cluster's file, which may be in a repository
        // (open problem 181).
        Assert.True(File.Exists(Path.Combine(
            _directory.Inside("kept"), SliceDelivery.AuthorityCertificate)));
        Assert.False(Directory.Exists(Path.Combine(
            Path.GetDirectoryName(cluster.Path)!, SliceDelivery.AuthorityFolder)));

        NodeDelivery written = delivered[1];
        Assert.True(File.Exists(Assert.IsType<SliceNotShipped>(
            written.Outcome.Value).Path));
        Assert.Contains("not shipped", written.Said, StringComparison.Ordinal);
    }

    [Fact]
    public void ANodeTheRuntimeWillNotSliceIsRefusedInItsWordsAndStopsNoOther()
    {
        string refused = Estate.Cluster.Nodes[1];

        // A node whose own [service] names another than its key does not
        // slice, and the runtime refuses an edit that would write one; a
        // file written by hand can hold it. The other node still slices.
        string path = Estate.Written(_directory.Path).Path;
        File.AppendAllText(path, $"[nodes.{refused}.service]\nnode_name = \"elsewhere\"\n");
        ClusterConfiguration cluster = ClusterConfiguration.Open(path);
        SliceDelivery delivery =
            new(cluster.Path, _directory.Inside("slices"), null, _directory.Inside("kept"));

        IReadOnlyList<NodeDelivery> delivered = delivery.Deliver(cluster, _publisher);

        NodeDelivery bad = Assert.Single(delivered, node => node.Node == refused);
        Assert.IsType<SliceRefused>(bad.Outcome.Value);
        Assert.False(File.Exists(delivery.PathOf(refused)));
        Assert.NotEmpty(bad.Said);
        Assert.Contains(delivered, node => node.Outcome is SliceNotShipped);
    }

    [Fact]
    public async Task ConcurrentDeliveriesOfOneNodeDoNotCollide()
    {
        string path = Estate.Written(_directory.Path).Path;
        string here = Estate.Cluster.Nodes[0];
        SliceDelivery delivery =
            new(path, _directory.Inside("slices"), here, _directory.Inside("kept"));
        const int Writers = 8;
        const string NotWritten = "REFUSED: sliced, and not written";

        // Each writer delivers a text of its own, so a slice written whole is
        // told from one half one writer's and half another's.
        string[] texts = [.. Enumerable.Range(0, Writers).Select(writer =>
        {
            ClusterConfiguration cluster = ClusterConfiguration.Open(path);
            Assert.True(cluster.TryEdit(
                new ValueAssignment(["service"], ["name"], $"\"w{writer}\""), out string e), e);
            return cluster.Text;
        })];
        string[] slices = [.. texts.Select(text =>
        {
            Assert.True(NodeSlice.TrySlice(
                text, here, out IReadOnlyList<NodeSlice> slice, out string why), why);
            return slice[0].Text;
        })];

        for (int round = 0; round < 20; round++)
        {
            using Barrier start = new(Writers);
            Task<NodeDelivery>[] deliveries = [.. texts.Select(text =>
                Task.Factory.StartNew(
                    () =>
                    {
                        start.SignalAndWait();
                        return delivery.Deliver(text, here, _publisher);
                    },
                    CancellationToken.None,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default))];

            // No writer trips over another's temporary file. Where the
            // platform refuses two renames onto one file at the same instant
            // (Windows), the one refused says so in words, and the slice on
            // disk is still one writer's, whole.
            NodeDelivery[] delivered = await Task.WhenAll(deliveries);
            Assert.Contains(delivered, node => node.Outcome is SliceShipped);
            Assert.All(delivered, node => Assert.True(
                node.Outcome is SliceShipped
                    || node.Said.StartsWith(NotWritten, StringComparison.Ordinal),
                node.Said));
            Assert.Contains(
                Unsigned(await File.ReadAllTextAsync(
                    delivery.PathOf(here), TestContext.Current.CancellationToken)),
                slices);
            Assert.Equal(
                [SliceDelivery.FileName],
                Directory.GetFiles(Path.GetDirectoryName(delivery.PathOf(here))!)
                    .Select(Path.GetFileName));
        }
    }

    [Fact]
    public void ADeliveryIsNotStoppedByAnotherDeliveryWritingBesideIt()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        string here = Estate.Cluster.Nodes[0];
        SliceDelivery delivery =
            new(cluster.Path, _directory.Inside("slices"), here, _directory.Inside("kept"));
        string slice = delivery.PathOf(here);
        Directory.CreateDirectory(Path.GetDirectoryName(slice)!);

        // Another delivery's temporary file, open and being written: once,
        // every delivery wrote <slice>.writing, and this one was refused.
        using (new FileStream(
            $"{slice}.writing", FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            NodeDelivery delivered = delivery.Deliver(cluster.Text, here, _publisher);

            Assert.True(delivered.Outcome is SliceShipped, delivered.Said);
        }
    }

    [Fact]
    public void ADeliveryWhoseClusterTextWasReplacedSinceDeliversNothing()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        SliceDelivery delivery =
            new(cluster.Path, _directory.Inside("slices"), Estate.Cluster.Nodes[0],
                _directory.Inside("kept"));

        // A newer save replaced the file after this one read it.
        File.AppendAllText(cluster.Path, "# saved by a newer save\n");

        IReadOnlyList<NodeDelivery> delivered = delivery.Deliver(cluster, _publisher);

        Assert.Equal(cluster.Nodes, delivered.Select(node => node.Node));
        Assert.All(delivered, node =>
        {
            Assert.IsType<SliceRefused>(node.Outcome.Value);
            Assert.StartsWith("REFUSED:", node.Said, StringComparison.Ordinal);
            Assert.Contains("a newer save replaced it", node.Said, StringComparison.Ordinal);
            Assert.False(File.Exists(delivery.PathOf(node.Node)));
        });
    }

    [Fact]
    public void AStatedAdministratorOrDisposedProofCannotWriteOrSign()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        SliceDelivery delivery =
            new(cluster.Path, _directory.Inside("slices"), null, _directory.Inside("kept"));
        using RoleContext claimed = new(Role.Administrator, RoleAssignment.ProcessCaller());
        using RoleContext lower = new(Role.Operator, RoleAssignment.ProcessCaller())
        {
            Isolated = true,
        };
        _publisher.Dispose();
        string before = File.ReadAllText(cluster.Path);
        foreach (RoleContext caller in new[] { claimed, lower, _publisher })
        {
            Assert.False(cluster.TryWrite(caller, out _));
            Assert.All(delivery.Deliver(cluster, caller), item =>
                Assert.IsType<SliceRefused>(item.Outcome.Value));
        }
        Assert.Equal(before, File.ReadAllText(cluster.Path));
        Assert.False(Directory.Exists(delivery.Directory));
        Assert.False(Directory.Exists(_directory.Inside("kept")));
    }

    [Fact]
    public void LostGrantBeforeRenameLeavesTheOriginalFile()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        string before = File.ReadAllText(cluster.Path);
        Assert.Throws<UnauthorizedAccessException>(() =>
            WholeFile.Replace(cluster.Path, "unapproved", () => false));
        Assert.Equal(before, File.ReadAllText(cluster.Path));
        Assert.Single(Directory.GetFiles(_directory.Path));
    }

    public void Dispose()
    {
        _publisher.Dispose();
        _directory.Dispose();
    }
}
