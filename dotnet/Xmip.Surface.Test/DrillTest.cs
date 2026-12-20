using Xmip.Abi.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The drill every surface walks, over a System Tests cluster as a roll
/// publishes one: it starts at the cluster and never above it, each stage has
/// the figures taken on it and the Locations beneath it, and every row names
/// the leaf that explains it, so the next step toward the cause is always on
/// the row (the owner, 2026-09-26: *drill-down does not work and datapoints
/// are wrong*). What the CLI, the PowerShell module and the three web views
/// show is these answers; each assertion here is a number one of them showed
/// wrong until that day.
/// </summary>
public sealed class DrillTest
{
    private static readonly string s_fixture =
        Path.Combine(AppContext.BaseDirectory, "Fixture", "cluster.xmip");

    private static readonly TestCluster s_test = TestCluster.Read();

    // The cluster and the fixture's nodes as scopes, by what each declares.
    private static readonly string s_cluster = s_test.Scope;
    private static readonly string s_receiving = $"{s_cluster}/node/{s_test.WithRole("receiving")}";
    private static readonly string s_sending = $"{s_cluster}/node/{s_test.WithRole("sending")}";

    [Fact]
    public void TheDrillStartsAtTheClusterAndAnEmptyScopeIsIt()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        IOperatorSurface surface = snapshot;

        Assert.Equal(s_cluster, surface.Root());
        Assert.Equal(
            [s_cluster],
            ScopeSelection.Of(surface, string.Empty, out _)!.Scopes);
        Assert.Equal(
            [$"{s_cluster}/node"],
            surface.Children(surface.Root())
                .Select(item => item.Scope));
    }

    [Fact]
    public void AStageCountsWhatWasTakenOnItAndListsItsLocations()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        IOperatorSurface surface = snapshot;
        ScopeIndex index = surface.Index();

        // Each artifact by kind and name: the stage begins at each kind on it,
        // read by the kind's title, and its card counts the kind it configures
        // (ADR-0027, amendment 2026-12-09).
        Assert.Equal([$"{s_receiving}/ReceiveLocation"], index.StageScopes("receive"));
        Assert.Equal("Receive Location", index.Label($"{s_receiving}/ReceiveLocation"));
        Assert.Equal(
            [$"{s_receiving}/ReceiveLocation/file", $"{s_receiving}/ReceiveLocation/tcp"],
            surface.Locations("receive"));
        Assert.Equal(2, surface.Locations("send").Count);
        Assert.Equal(6UL, surface.Stage("receive").Streams);
        Assert.Null(surface.Stage("receive").Messages);
        Assert.Equal(6UL, surface.Stage("process").Journeys);
        Assert.Equal(5UL, surface.Stage("send").Messages);
    }

    [Fact]
    public void ASubscriptionEveryNodeHoldsIsCountedOnceByItsName()
    {
        // Until 2026-11-11 the Work Process card counted each Subscription
        // once for every node that published it.
        using TestFolder folder = new("drill");
        string path = folder.Inside("drill.xmip");
        string[] names = ["Sales orders", "Invoices", "Payments"];
        string records = string.Concat(
            new[] { s_receiving, s_sending }.SelectMany(node => names.Select(name => $"""
                [[records]]
                scope = "{node}/Subscription/{Uri.EscapeDataString(name)}"
                state = "fine"

                """)));
        File.WriteAllText(path, $"node = \"{s_cluster}\"\n{records}");
        using SnapshotOperator snapshot = new(path);
        IOperatorSurface surface = snapshot;

        // Each by its name decoded, as configured.
        Assert.Equal(
            names.Order(StringComparer.Ordinal),
            surface.Locations("process").Select(surface.Index().Label));
    }

    [Fact]
    public void ALocationsOwnVerdictIsNotLostBehindWhatIsBeneathIt()
    {
        // 2026-09-26: a sending node's dns/regex Send Location was Done, its
        // identity step beneath it fine, and the drill's last step showed only
        // the fine step.
        using TestFolder folder = new("drill");
        string path = folder.Inside("drill.xmip");
        File.WriteAllText(path, $$"""
            node = "{{s_cluster}}"
            [[records]]
            scope = "{{s_sending}}/SendPort/dns/regex"
            state = "done"
            severity = 90
            evidence = "no port was free"
            [[records]]
            scope = "{{s_sending}}/SendPort/dns/regex/identity"
            state = "fine"
            """);
        using SnapshotOperator snapshot = new(path);
        IOperatorSurface surface = snapshot;
        string location = $"{s_sending}/SendPort/dns/regex";

        Assert.Equal("no port was free", surface.Index().Own(location)?.Evidence);
        Assert.Equal(["identity"], surface.Index().Branches(location).Select(b => b.Label));
        Assert.Equal(location, surface.Describe(location).Worst);
        Assert.Equal(location, surface.Describe(s_cluster).Worst);
    }

    [Fact]
    public void ACountOffTheMessagePathIsNoFigureOfAStage()
    {
        // 2026-09-26: the Receive card said 96,968 Streams, of which a few
        // thousand were received; the rest were the daily backlog's drain.
        using TestFolder folder = new("drill");
        string path = folder.Inside("drill.xmip");
        File.WriteAllText(path, $$"""
            node = "{{s_cluster}}"
            [[records]]
            scope = "{{s_receiving}}/ReceiveLocation/http/json"
            state = "fine"
            [[records]]
            scope = "{{s_receiving}}/daily-backlog/drain"
            state = "fine"
            [[counts]]
            counted = "streams"
            value = 3
            scope = "{{s_receiving}}/ReceiveLocation"
            [[counts]]
            counted = "streams"
            value = 900
            scope = "{{s_receiving}}/daily-backlog"
            """);
        using SnapshotOperator snapshot = new(path);
        IOperatorSurface surface = snapshot;

        Assert.Equal(903UL, surface.Figures(s_cluster).Streams);
        Assert.Equal(3UL, surface.Stage("receive").Streams);
        Assert.Equal(3UL, surface.MessagePath().Streams);
        FigureWatch watch = new();
        Assert.Equal(FigureFlow.Unknown,
            watch.SeeMessagePath(surface, surface.Index(), DateTimeOffset.UnixEpoch));
        Assert.Equal(surface.MessagePath(), watch.Current);
        Assert.Equal(3UL, surface.Figures($"{s_receiving}/ReceiveLocation").Streams);
    }

    [Fact]
    public void ANodeAndItsStageHaveFiguresOfTheirOwn()
    {
        // Until 2026-09-26 a roll wrote only its sums, and every node and
        // stage showed a dash for every figure on every surface.
        using SnapshotOperator snapshot = new(s_fixture);
        IOperatorSurface surface = snapshot;

        Assert.Equal(6UL, surface.Figures(s_receiving).Streams);

        // As old as the publication says, never "now": a stalled publisher is
        // not an idle estate (ADR-0027 clause 6).
        Assert.Equal(
            DateTimeOffset.UnixEpoch.AddTicks(1789111688000000000 / 100),
            surface.Figures(s_receiving).Observed);
        Assert.Equal(5UL, surface.Figures($"{s_sending}/SendPort").Messages);
        Assert.Null(surface.Figures(s_sending).Streams);
    }

    [Fact]
    public void EveryRowNamesTheLeafThatExplainsItSoTheNextStepIsOnTheRow()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        IOperatorSurface surface = snapshot;
        string worst = $"{s_sending}/SendPort/tcp/json";

        ScopeItem cluster = surface.Describe(s_cluster);
        Assert.Equal(HealthState.Holding, cluster.Health);
        Assert.Equal(worst, cluster.Worst);
        Assert.True(cluster.Troubled);

        // Step by step: each level's worst row is on the way to the leaf.
        string at = surface.Root();

        while (surface.Children(at) is { Count: > 0 } children)
        {
            ScopeItem next = children[0];
            Assert.Equal(worst, next.Worst);
            at = next.Scope;
        }

        Assert.Equal(worst, at);
        ScopeItem leaf = surface.Describe(at);
        Assert.False(leaf.IsContainer);
        Assert.Equal("2/3 rounds passed, 1 failed", leaf.Evidence);
        Assert.Equal($"node/{s_test.WithRole("sending")}/SendPort/tcp/json", leaf.Name);
    }
}
