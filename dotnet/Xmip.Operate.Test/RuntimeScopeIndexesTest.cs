using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeScopeIndexes"/> crosses section 28.1 of
/// <c>xmip_operate.h</c> to the runtime this estate built. The tree is
/// tested in Rust, where it is written (<c>operate::surface::scope_index</c>);
/// these prove the crossing: a record answered by its place, a scope's
/// children worst first, the lists and a selection, a refusal carried as the
/// runtime's sentence, and the composed rules.
/// </summary>
public sealed class RuntimeScopeIndexesTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's first node, and a Location received on and a Port
    // sent from there.
    private static readonly string s_node = s_cluster.NodeScope(0);
    private static readonly string s_received = $"{s_node}/ReceiveLocation/tcp";
    private static readonly string s_sent = $"{s_node}/SendPort/out";

    private static readonly DateTimeOffset s_seen = new(2026, 9, 11, 12, 0, 0, TimeSpan.Zero);

    private static RuntimeScopeIndexes Indexes => RuntimeRulesTest.Rules.ScopeIndexes;

    private static ScopeIndexHandle Built()
    {
        return Indexes.Build(
            [
                new HealthRecord(s_received, HealthState.Fine, 0, string.Empty, s_seen),
                new HealthRecord(s_sent, HealthState.Holding, 70, "disk full", s_seen),
            ],
            [(s_received, Counted.Messages, 3UL, (DateTimeOffset?)s_seen)],
            4,
            "test");
    }

    [Fact]
    public void AScopeIsAnsweredByItsRecordsPlacesAndItsChildrenWorstFirst()
    {
        using ScopeIndexHandle index = Built();
        ScopePlacement? node = Indexes.Placed(index, $"{s_node}/");

        Assert.NotNull(node);
        Assert.Equal(s_node, node.Scope);
        Assert.Equal([1, 0], node.Leaves);
        Assert.True(node.IsContainer);
        Assert.Equal(3UL, node.Sums[1]);
        Assert.Null(node.Sums[0]);
        Assert.Null(Indexes.Placed(index, TestCluster.ReadOther().Scope));
        Assert.Equal(
            ["Send Port", "Receive Location"],
            Indexes.Children(index, node.Scope).Select(child => child.Label));

        (ulong revision, int leaves, int scopes, DateTimeOffset? observed, string source) =
            Indexes.Facts(index);

        Assert.Equal((4UL, 2, "test", s_seen), (revision, leaves, source, observed));
        Assert.True(scopes > 2);
    }

    [Fact]
    public void ListsLabelsAndASelectionAreTheTrees()
    {
        using ScopeIndexHandle index = Built();

        Assert.Equal(
            [$"{s_node}/SendPort"],
            Indexes.List(index, OperateAbi.ScopeListStageScopes, "send"));
        Assert.Equal(
            [s_cluster.Name], Indexes.List(index, OperateAbi.ScopeListNodes, string.Empty));
        Assert.Equal([s_sent], Indexes.List(index, OperateAbi.ScopeListMatching, "*/out"));
        Assert.Equal([s_sent], Indexes.List(index, OperateAbi.ScopeListConfigured, "send"));
        Assert.Equal("Send Port", Indexes.Label(index, $"{s_node}/SendPort"));
        Assert.Equal(1, Indexes.WorstAtStage(index, "send"));
        Assert.Equal(3UL, Indexes.Measure(index, s_received, Counted.Messages, s_seen)!.Value);
        Assert.True(
            Indexes.TrySelect(
                index,
                $"{s_cluster.Scope}/node/*/SendPort",
                "SRC",
                out string? chosen,
                out string? refused),
            refused);
        Assert.Contains("\"patterned\":true", chosen, StringComparison.Ordinal);
        Assert.False(
            Indexes.TrySelect(index, $"{s_cluster.Scope}/none*", "SRC", out _, out refused));
        Assert.StartsWith("REFUSED  no scope matches", refused, StringComparison.Ordinal);
        Assert.EndsWith("source SRC", refused, StringComparison.Ordinal);
    }

    [Fact]
    public void ARelativeAndASumAreTheTreesRules()
    {
        Assert.Equal(
            $"{s_node}/SendPort", Indexes.Relative(s_sent, OperateAbi.ScopeRelativeParent));
        Assert.Equal(s_node, Indexes.Relative(s_sent, OperateAbi.ScopeRelativeNodeScope));
        Assert.Equal(
            $"node/{s_cluster.Nodes[0]}/SendPort/out",
            Indexes.Relative(s_sent, OperateAbi.ScopeRelativeName));

        XmipFigures sum = Indexes.Sum(
        [
            new XmipFigures { Streams = 2, Published = 1, Observed = 1, ObservedUnixNanos = 5 },
            new XmipFigures { Streams = 3, Failed = 1, Published = 1 | 32 },
        ]);

        Assert.Equal(
            (5UL, 1UL, 33, 5L),
            (sum.Streams, sum.Failed, sum.Published, sum.ObservedUnixNanos));
    }
}
