using System.Diagnostics;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The publication as its tree, built once (ADR-0052, amendment 2026-09-15):
/// what it answers is what the record-by-record helpers answer, and it
/// answers a System Tests' worth of leaves in the time one render can afford.
/// </summary>
public sealed class ScopeIndexTest
{
    private static readonly DateTimeOffset s_seen = new(2026, 9, 15, 8, 0, 0, TimeSpan.Zero);

    private static readonly TestCluster s_cluster = TestCluster.Read();

    // Nodes of the test cluster by what each declares, each directly beneath
    // the root as in a node's own publication; the work processing node published
    // nothing here.
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_sender = s_cluster.WithRole("sending");
    private static readonly string s_received = ScopeTree.Root + s_receiver;
    private static readonly string s_sent = ScopeTree.Root + s_sender;
    private static readonly string s_silent =
        ScopeTree.Root + s_cluster.WithRole("work-processing");

    private static readonly HealthRecord[] s_leaves =
    [
        Leaf($"{s_received}/ReceiveLocation/orders", HealthState.Fine),
        Leaf($"{s_received}/ReceiveLocation/party", HealthState.Done, 95, "refused"),
        Leaf($"{s_received}/Subscription/approval", HealthState.Stressed, 55, "waiting"),
        Leaf($"{s_sent}/SendPort/warehouse", HealthState.Paused, 30, "paused by alice"),
        Leaf($"{s_sent}/SendPort/billing", HealthState.Fine),
    ];

    private static readonly ScopeCount[] s_counts =
    [
        new($"{s_received}/ReceiveLocation", Counted.Streams, 3, s_seen),
        new($"{s_sent}/SendPort", Counted.Messages, 7, s_seen),
        new($"{s_received}/ReceiveLocation", Counted.Failed, 1, null),
    ];

    [Fact]
    public void BranchesAreWhatTheHelpersSay()
    {
        ScopeIndex index = ScopeIndex.Build(s_leaves, s_counts, 1, "test");

        Assert.Equal(ScopeTree.Branches(s_leaves, ScopeTree.Root), index.Branches(ScopeTree.Root));
        Assert.Equal(
            ScopeTree.Branches(s_leaves, $"{s_received}/ReceiveLocation"),
            index.Branches($"{s_received}/ReceiveLocation"));
        Assert.Empty(index.Branches(s_silent));
    }

    [Fact]
    public void HealthIsWorstFirstAndOnlyWhatIsBeneath()
    {
        ScopeIndex index = ScopeIndex.Build(s_leaves, s_counts, 1, "test");

        Assert.Equal(ScopeTree.WorstFirst(s_leaves), index.Health(ScopeTree.Root));
        Assert.Equal(
            [$"{s_sent}/SendPort/warehouse", $"{s_sent}/SendPort/billing"],
            index.Health(s_sent).Select(record => record.Scope));
        Assert.Equal("refused", index.Worst(ScopeTree.Root)!.Evidence);
        Assert.Equal(5, index.Leaves);
        Assert.Equal(
            new[] { s_receiver, s_sender }.Order(StringComparer.Ordinal), index.Nodes());
    }

    [Fact]
    public void AParentHoldsAndALeafKeepsItsOwnMood()
    {
        ScopeIndex index = ScopeIndex.Build(s_leaves, s_counts, 1, "test");

        Assert.Equal(HealthState.Holding, index.Rollup(ScopeTree.Root));
        Assert.Equal(HealthState.Holding, index.Rollup(s_received));
        Assert.Equal(HealthState.Done, index.Rollup($"{s_received}/ReceiveLocation/party"));
        Assert.Equal(HealthState.Fine, index.Rollup($"{s_sent}/SendPort/billing"));
        Assert.Null(index.Rollup(s_silent));
    }

    [Fact]
    public void FiguresSumUpwardAndAnUnpublishedFigureIsAbsent()
    {
        ScopeIndex index = ScopeIndex.Build(s_leaves, s_counts, 1, "test");

        Figures root = index.Figures(ScopeTree.Root);
        Assert.Equal(3UL, root.Streams);
        Assert.Equal(7UL, root.Messages);
        Assert.Equal(1UL, root.Failed);
        Assert.Null(root.Journeys);
        Assert.Equal(s_seen, root.Observed);

        Assert.Equal(3UL, index.Figures(s_received).Streams);
        Assert.Null(index.Figures(s_received).Messages);
        Assert.Null(index.Measure(s_sent, Counted.Streams));
        Assert.Equal(7UL, index.Measure($"{s_sent}/SendPort", Counted.Messages)!.Value);
    }

    [Fact]
    public void ASystemTestsWorthOfLeavesIsIndexedWithinOneRender()
    {
        // Eleven thousand leaves is what a roll publishes every second; the
        // board must read it in a fraction of that (2026-09-15).
        List<HealthRecord> many = [];

        for (int node = 0; node < 12; node++)
        {
            // The kind each stage configures, where a roll publishes its
            // verdicts (ADR-0027, amendment 2026-12-09).
            foreach (string kind in (string[])["ReceiveLocation", "Subscription", "SendPort"])
            {
                for (int pair = 0; pair < 320; pair++)
                {
                    many.Add(Leaf(
                        $"{s_cluster.Scope}/node/{s_receiver}-{node}/{kind}/transport-{pair % 40}"
                        + $"/contract-{pair}",
                        pair % 97 == 0 ? HealthState.Stressed : HealthState.Fine,
                        (byte)(pair % 97 == 0 ? 55 : 0)));
                }
            }
        }

        // Once to warm the code, then the measured build; the suite runs its
        // classes in parallel, so the bound is generous and still a fraction
        // of the second between publications.
        _ = ScopeIndex.Build(many, [], 0, "warm");
        Stopwatch clock = Stopwatch.StartNew();
        ScopeIndex index = ScopeIndex.Build(many, [], 1, "test");
        IReadOnlyList<Branch> nodes = index.Branches($"{s_cluster.Scope}/node");
        IReadOnlyList<HealthRecord> all = index.Health(ScopeTree.Root);
        clock.Stop();

        Assert.Equal(many.Count, index.Leaves);
        Assert.Equal(12, nodes.Count);
        Assert.Equal(HealthState.Stressed, all[0].State);
        Assert.True(clock.ElapsedMilliseconds < 2_000, $"took {clock.ElapsedMilliseconds} ms");
    }

    private static HealthRecord Leaf(
        string scope, HealthState state, byte severity = 0, string evidence = "")
    {
        return new HealthRecord(scope, state, severity, evidence, s_seen);
    }
}
