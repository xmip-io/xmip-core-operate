using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// What the owner asked of every observation on 2026-11-10, read once in
/// <see cref="IOperatorSurface"/> for every view, command and cmdlet: from and
/// to on every row, as the runtime says them; the Work Process, never a bare
/// process, wherever a stage segment is read; and the Work Process card that
/// says none is placed while the process stage holds Subscriptions alone
/// (ADR-0052, amendment 2026-11-11).
/// </summary>
public sealed class FromToTest
{
    private static readonly TestCluster s_test = TestCluster.Read();
    private static readonly string s_cluster = s_test.Scope;
    private static readonly string s_processor = s_test.WithRole("work-processing");
    private static readonly string s_node = $"{s_cluster}/node/{s_processor}";

    // A node that receives at In, routes by onward to the Send Port Out, and
    // draws both, as a running node publishes itself.
    private static string Written(TestFolder folder)
    {
        string path = folder.Inside("from-to.xmip");
        File.WriteAllText(path, $$"""
            node = "{{s_cluster}}"

            [[records]]
            scope = "{{s_node}}/receive/In"
            state = "fine"

            [[records]]
            scope = "{{s_node}}/receive/In/delivery"
            state = "stressed"
            severity = 60
            evidence = "a document no Subscription takes was dropped"

            [[records]]
            scope = "{{s_node}}/process/onward"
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
            scope = "{{s_node}}/receive/In"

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

        FromTo location = surface.FromTo($"{s_node}/receive/In");
        Assert.Equal($"In [{s_processor}]", location.From);
        Assert.Equal("Out", location.To);
        Assert.Equal(location, surface.FromTo($"{s_node}/receive/In/delivery"));
        Assert.Equal(FromTo.None, surface.FromTo(s_cluster));

        ScopeItem row = surface.Describe($"{s_node}/receive/In");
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
        Assert.Equal(FromTo.None, surface.FromTo($"{s_node}/receive"));
        Assert.True(surface.FromTo($"{s_node}/receive/In/delivery").Beneath);
    }

    [Fact]
    public void AStageSegmentReadsAsItsTitleOnEverySurfaceThatShowsIt()
    {
        using TestFolder folder = new("from-to");
        using SnapshotOperator snapshot = new(Written(folder));
        IOperatorSurface surface = snapshot;
        ScopeIndex index = surface.Index();

        Assert.Equal("Work Process", index.Label($"{s_node}/process"));
        Assert.Equal("onward", index.Label($"{s_node}/process/onward"));
        Assert.Equal(s_processor, index.Label(s_node));
        Assert.Equal(
            ["Work Process", "onward"],
            ScopeTree.Trail($"{s_node}/process/onward", s_cluster, index)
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
            scope = "{{s_node}}/process/Sales order handling"
            state = "fine"
            """);
        using SnapshotOperator appended = new(path);
        IOperatorSurface again = appended;
        Assert.False(
            again.NoWorkProcessPlaced("process"),
            "something beneath the stage that no Subscription is: a Work Process");
    }
}
