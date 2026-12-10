using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// What the owner asked of every observation on 2026-11-10, read once in
/// <see cref="IOperatorSurface"/> for every view, command and cmdlet: from and
/// to on every row, as the runtime says them; each kind by its title — the
/// Work Process, never a bare process — and each name decoded, wherever a
/// segment is read (ADR-0027, amendment 2026-12-09); and the Work Process card that
/// says none is placed while the process stage holds Subscriptions alone
/// (ADR-0052, amendment 2026-11-11).
/// </summary>
public sealed class FromToTest
{
    private static readonly TestCluster s_test = TestCluster.Read();
    private static readonly string s_cluster = s_test.Scope;
    private static readonly string s_processor = s_test.WithRole("work-processing");
    private static readonly string s_node = $"{s_cluster}/node/{s_processor}";

    // The Receive Location In beneath its Receive Port, by kind and name.
    private static readonly string s_in = $"{s_node}/ReceivePort/Orders/ReceiveLocation/In";

    // A node that receives at In, routes by onward to the Send Port Out, and
    // draws both, as a running node publishes itself.
    private static string Written(TestFolder folder)
    {
        string path = folder.Inside("from-to.xmip");
        File.WriteAllText(path, $$"""
            node = "{{s_cluster}}"

            [[records]]
            scope = "{{s_in}}"
            state = "fine"

            [[records]]
            scope = "{{s_in}}/delivery"
            state = "stressed"
            severity = 60
            evidence = "a document no Subscription takes was dropped"

            [[records]]
            scope = "{{s_node}}/Subscription/onward"
            state = "fine"

            [[subscriptions]]
            node = "{{s_node}}"
            name = "onward"
            send_ports = ["Out"]

            [topology]
            observed_unix_nanos = 5

            [[topology.nodes]]
            id = "node/{{s_processor}}/receive/In"
            kind = "endpoint"
            scope = "{{s_in}}"

            [[topology.links]]
            id = "in"
            from = "node/{{s_processor}}/receive/In"
            to = "node/{{s_processor}}/process/onward"
            """);
        return path;
    }

    [Fact]
    public void ARowAndWhatIsBeneathItSayFromAndToInTheRuntimesWords()
    {
        using TestFolder folder = new("from-to");
        using SnapshotOperator snapshot = new(Written(folder));
        IOperatorSurface surface = snapshot;

        FromTo location = surface.FromTo(s_in);
        Assert.Equal($"In [{s_processor}]", location.From);
        Assert.Equal("Out", location.To);
        Assert.Equal(location, surface.FromTo($"{s_in}/delivery"));
        Assert.Equal(FromTo.None, surface.FromTo(s_cluster));

        ScopeItem row = surface.Describe(s_in);
        Assert.Equal(($"In [{s_processor}]", "Out"), (row.CameFrom, row.WentTo));
        Assert.Equal(
            ["Out"],
            Assert.Single(surface.Subscriptions().Subscriptions).Reaches);
    }

    [Fact]
    public void ANodeSaysItsOwnFromAndToAndWhatCarriesNoTrafficBeneathItSaysNone()
    {
        // ADR-0052, amendment 2026-12-09: a node's capability, certificate,
        // configuration and pressure carry no traffic and say no from or to.
        using TestFolder folder = new("from-to");
        string path = Written(folder);
        File.AppendAllText(path, $$"""

            [[topology.nodes]]
            id = "node/{{s_processor}}"
            kind = "node"
            scope = "{{s_node}}"

            [[topology.nodes]]
            id = "party/sending/node/{{s_processor}}"
            kind = "party"
            label = "TX-Party 1"

            [[topology.links]]
            id = "party"
            from = "party/sending/node/{{s_processor}}"
            to = "node/{{s_processor}}/receive"
            protocol = "file"
            """);
        using SnapshotOperator snapshot = new(path);
        IOperatorSurface surface = snapshot;

        FromTo node = surface.FromTo(s_node);
        Assert.Equal("TX-Party 1 over file", node.From);
        Assert.False(node.Beneath);
        Assert.Equal(FromTo.None, surface.FromTo($"{s_node}/capability/receive"));
        Assert.Equal(FromTo.None, surface.FromTo($"{s_node}/pressure/carries/small"));
        // A stage's box carries none of its own; a Receive Location's
        // leaves carry its traffic (ADR-0027, amendment 2026-12-09).
        Assert.Equal(FromTo.None, surface.FromTo($"{s_node}/ReceivePort"));
        Assert.True(surface.FromTo($"{s_in}/delivery").Beneath);
    }

    [Fact]
    public void AKindReadsAsItsTitleAndANameAsConfiguredOnEverySurfaceThatShowsIt()
    {
        using TestFolder folder = new("from-to");
        string path = Written(folder);
        File.AppendAllText(path, $$"""

            [[records]]
            scope = "{{s_node}}/WorkProcess/Order%20in%20parts"
            state = "fine"
            """);
        using SnapshotOperator snapshot = new(path);
        IOperatorSurface surface = snapshot;
        ScopeIndex index = surface.Index();

        Assert.Equal("Subscription", index.Label($"{s_node}/Subscription"));
        Assert.Equal("onward", index.Label($"{s_node}/Subscription/onward"));
        Assert.Equal("Receive Port", index.Label($"{s_node}/ReceivePort"));
        Assert.Equal("Work Process", index.Label($"{s_node}/WorkProcess"));
        Assert.Equal("Order in parts", index.Label($"{s_node}/WorkProcess/Order%20in%20parts"));
        Assert.Equal(s_processor, index.Label(s_node));
        Assert.Equal(
            ["Receive Port", "Orders", "Receive Location", "In"],
            ScopeTree.Trail(s_in, s_cluster, index)
                .Skip(3)
                .Select(crumb => crumb.Label));
    }

    [Fact]
    public void TheWorkProcessCardSaysNoneIsPlacedWhileOnlySubscriptionsAreThere()
    {
        using TestFolder folder = new("from-to");
        string path = Written(folder);
        using SnapshotOperator snapshot = new(path);
        IOperatorSurface surface = snapshot;

        Assert.True(surface.NoWorkProcessPlaced("process"));
        Assert.False(surface.NoWorkProcessPlaced("receive"), "a Location is no Subscription");

        File.AppendAllText(path, $$"""

            [[records]]
            scope = "{{s_node}}/WorkProcess/Sales%20order%20handling"
            state = "fine"
            """);
        using SnapshotOperator appended = new(path);
        IOperatorSurface again = appended;
        Assert.False(
            again.NoWorkProcessPlaced("process"),
            "a Work Process placed on the stage beside the Subscriptions");
    }
}
