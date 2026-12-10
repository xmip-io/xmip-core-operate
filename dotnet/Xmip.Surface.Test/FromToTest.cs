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
    private static readonly TestCluster Test = TestCluster.Read();
    private static readonly string Cluster = Test.Scope;
    private static readonly string Processor = Test.WithRole("work-processing");
    private static readonly string Node = $"{Cluster}/node/{Processor}";

    // The Receive Location In beneath its Receive Port, by kind and name.
    private static readonly string In = $"{Node}/ReceivePort/Orders/ReceiveLocation/In";

    // A node that receives at In, routes by onward to the Send Port Out, and
    // draws both, as a running node publishes itself.
    private static string Written(TestFolder folder)
    {
        string path = folder.Inside("from-to.xmip");
        File.WriteAllText(path, $$"""
            node = "{{Cluster}}"

            [[records]]
            scope = "{{In}}"
            state = "fine"

            [[records]]
            scope = "{{In}}/delivery"
            state = "stressed"
            severity = 60
            evidence = "a document no Subscription takes was dropped"

            [[records]]
            scope = "{{Node}}/Subscription/onward"
            state = "fine"

            [[subscriptions]]
            node = "{{Node}}"
            name = "onward"
            send_ports = ["Out"]

            [topology]
            observed_unix_nanos = 5

            [[topology.nodes]]
            id = "node/{{Processor}}/receive/In"
            kind = "endpoint"
            scope = "{{In}}"

            [[topology.links]]
            id = "in"
            from = "node/{{Processor}}/receive/In"
            to = "node/{{Processor}}/process/onward"
            """);
        return path;
    }

    [Fact]
    public void ARowAndWhatIsBeneathItSayFromAndToInTheRuntimesWords()
    {
        using TestFolder folder = new("from-to");
        IOperatorSurface surface = new SnapshotOperator(Written(folder));

        FromTo location = surface.FromTo(In);
        Assert.Equal($"In [{Processor}]", location.From);
        Assert.Equal("Out", location.To);
        Assert.Equal(location, surface.FromTo($"{In}/delivery"));
        Assert.Equal(FromTo.None, surface.FromTo(Cluster));

        ScopeItem row = surface.Describe(In);
        Assert.Equal(($"In [{Processor}]", "Out"), (row.CameFrom, row.WentTo));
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
            id = "node/{{Processor}}"
            kind = "node"
            scope = "{{Node}}"

            [[topology.nodes]]
            id = "party/sending/node/{{Processor}}"
            kind = "party"
            label = "TX-Party 1"

            [[topology.links]]
            id = "party"
            from = "party/sending/node/{{Processor}}"
            to = "node/{{Processor}}/receive"
            protocol = "file"
            """);
        IOperatorSurface surface = new SnapshotOperator(path);

        FromTo node = surface.FromTo(Node);
        Assert.Equal("TX-Party 1 over file", node.From);
        Assert.False(node.Beneath);
        Assert.Equal(FromTo.None, surface.FromTo($"{Node}/capability/receive"));
        Assert.Equal(FromTo.None, surface.FromTo($"{Node}/pressure/carries/small"));
        // A stage's box carries none of its own; a Receive Location's
        // leaves carry its traffic (ADR-0027, amendment 2026-12-09).
        Assert.Equal(FromTo.None, surface.FromTo($"{Node}/ReceivePort"));
        Assert.True(surface.FromTo($"{In}/delivery").Beneath);
    }

    [Fact]
    public void AKindReadsAsItsTitleAndANameAsConfiguredOnEverySurfaceThatShowsIt()
    {
        using TestFolder folder = new("from-to");
        string path = Written(folder);
        File.AppendAllText(path, $$"""

            [[records]]
            scope = "{{Node}}/WorkProcess/Order%20in%20parts"
            state = "fine"
            """);
        IOperatorSurface surface = new SnapshotOperator(path);
        ScopeIndex index = surface.Index();

        Assert.Equal("Subscription", index.Label($"{Node}/Subscription"));
        Assert.Equal("onward", index.Label($"{Node}/Subscription/onward"));
        Assert.Equal("Receive Port", index.Label($"{Node}/ReceivePort"));
        Assert.Equal("Work Process", index.Label($"{Node}/WorkProcess"));
        Assert.Equal("Order in parts", index.Label($"{Node}/WorkProcess/Order%20in%20parts"));
        Assert.Equal(Processor, index.Label(Node));
        Assert.Equal(
            ["Receive Port", "Orders", "Receive Location", "In"],
            ScopeTree.Trail(In, Cluster, index)
                .Skip(3)
                .Select(crumb => crumb.Label));
    }

    [Fact]
    public void TheWorkProcessCardSaysNoneIsPlacedWhileOnlySubscriptionsAreThere()
    {
        using TestFolder folder = new("from-to");
        string path = Written(folder);
        IOperatorSurface surface = new SnapshotOperator(path);

        Assert.True(surface.NoWorkProcessPlaced("process"));
        Assert.False(surface.NoWorkProcessPlaced("receive"), "a Location is no Subscription");

        File.AppendAllText(path, $$"""

            [[records]]
            scope = "{{Node}}/WorkProcess/Sales%20order%20handling"
            state = "fine"
            """);
        IOperatorSurface again = new SnapshotOperator(path);
        Assert.False(
            again.NoWorkProcessPlaced("process"),
            "a Work Process placed on the stage beside the Subscriptions");
    }
}
