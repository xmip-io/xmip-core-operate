using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="PublicationReader"/> crosses to the runtime this estate built
/// and brings back what the runtime reads from a publication and a curve,
/// and what each topology value is called. The reading is tested in Rust,
/// where it is written; these prove the crossing: a document in, its records
/// out whole, and a stranger refused.
/// </summary>
public sealed class RuntimePublicationsTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The receiving node; a name made from it that carries what is not ASCII
    // across; and the receiving node beneath its cluster.
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_wide = $"{s_receiver}ö";
    private static readonly string s_node = $"{s_cluster.Scope}/node/{s_receiver}";

    private static PublicationReader Publications => RuntimeRulesTest.Rules.Publications;

    [Fact]
    public void APublicationCrossesAsTheRuntimeReadsItAndAStrangerIsRefused()
    {
        string text = $$"""
            source = "a publisher"
            node = "{{s_cluster.Scope}}"

            [[records]]
            scope = "{{s_node}}/ReceiveLocation/tcp"
            state = "done"
            severity = 90
            evidence = "refused"
            observed_unix_nanos = 1000

            [[records]]
            scope = "{{s_node}}/SendPort/tcp"
            state = "sulking"

            [[counts]]
            counted = "journeys"
            value = 4

            [[counts]]
            counted = "throughput"
            value = 1

            [run]
            cluster = "{{s_cluster.Name}}"
            nodes = ["{{s_receiver}}", "{{s_wide}}"]
            roles = ["{{s_receiver}}=receiving"]
            stress = "brutal"

            [topology]
            observed_unix_nanos = 5

            [[topology.nodes]]
            id = "cluster"
            kind = "virtual-machine"
            origin = "configured"
            state = "fine"

            [[topology.links]]
            id = "l"
            from = "cluster"
            to = "cluster"
            pattern = "fire-and-forget"
            attempts = 3
            """;

        Assert.True(
            Publications.TryRead(text, out Publication? read, out string? refusal), refusal);
        Assert.Equal(("a publisher", s_cluster.Scope), (read.Source, read.Node));
        Assert.Equal(
            [HealthState.Done, HealthState.Stressed],
            read.Records.Select(record => record.State));
        Assert.Equal(90, read.Records[0].Severity);
        MeasurementRecord journeys = Assert.Single(read.Counts);
        Assert.Equal((Counted.Journeys, 4UL, s_cluster.Scope),
            (journeys.Counted, journeys.Value, journeys.Scope));

        Assert.NotNull(read.Run);
        Assert.Equal([s_receiver, s_wide], read.Run.Nodes);
        Assert.Empty(read.Run.Tests);
        Assert.Equal("brutal", read.Run.Stress);

        Assert.NotNull(read.Topology);
        TopologyNode cluster = Assert.Single(read.Topology.Nodes);
        Assert.Equal(TopologyNodeKind.VirtualMachine, cluster.Kind);
        Assert.Equal(("cluster", null), (cluster.Label, cluster.ParentId));
        Assert.Equal("a publisher", read.Topology.Source);
        CommunicationLink link = Assert.Single(read.Topology.Links);
        Assert.Equal(
            (CommunicationPattern.FireAndForget, TopologyOrigin.Both, HealthState.Stressed, 3U),
            (link.Pattern, link.Origin, link.State, link.Attempts));

        Assert.False(Publications.TryRead("not = [toml", out _, out refusal));
        Assert.NotEmpty(refusal);
        Assert.True(
            Publications.TryRead(string.Empty, out Publication? bare, out refusal), refusal);
        Assert.Null(bare.Run);
        Assert.Null(bare.Topology);
    }

    /// <summary>What each topology value is called crosses whole — every
    /// value its enum defines has a word and a name — and a value the runtime
    /// does not define has neither.</summary>
    [Fact]
    public void EveryTopologyValueCrossesWithItsWordAndName()
    {
        PublicationReader reader = Publications;

        Assert.All(
            Enum.GetValues<TopologyNodeKind>(), kind => Assert.NotNull(reader.Words(kind)));
        Assert.All(
            Enum.GetValues<TopologyOrigin>(), origin => Assert.NotNull(reader.Words(origin)));
        Assert.All(
            Enum.GetValues<CommunicationPattern>(),
            pattern => Assert.NotNull(reader.Words(pattern)));

        Assert.Equal(
            new TopologyWord("virtual-machine", "virtual machine"),
            reader.Words(TopologyNodeKind.VirtualMachine));
        Assert.Equal(
            new TopologyWord("both", "configured and observed"),
            reader.Words(TopologyOrigin.Both));
        Assert.Equal(
            new TopologyWord("publish-consume", "Publish → consume"),
            reader.Words(CommunicationPattern.PublishConsume));
        Assert.Null(reader.Words((TopologyNodeKind)99));
        Assert.Null(reader.Words((TopologyOrigin)(-1)));
        Assert.Null(reader.Words((CommunicationPattern)7));

        Assert.All(
            Enum.GetValues<TopologyRelation>(),
            relation => Assert.NotNull(reader.Words(relation)));
        Assert.Equal(
            new TopologyWord("copies-to", "copies to"), reader.Words(TopologyRelation.CopiesTo));
        Assert.Null(reader.Words((TopologyRelation)7));

        // What a line means, the legend's hover: one sentence each, the
        // runtime's (ADR-0052, amendment 2026-12-08).
        Assert.All(
            Enum.GetValues<CommunicationPattern>(),
            pattern => Assert.EndsWith(".", reader.Meaning(pattern), StringComparison.Ordinal));
        Assert.All(
            Enum.GetValues<TopologyRelation>(),
            relation => Assert.EndsWith(".", reader.Meaning(relation), StringComparison.Ordinal));
        Assert.Equal(
            "A delivery that failed, followed by one or more attempts.",
            reader.Meaning(CommunicationPattern.Retry));
        Assert.Null(reader.Meaning((CommunicationPattern)7));
        Assert.Null(reader.Meaning((TopologyRelation)(-1)));
    }

    /// <summary>
    /// What a node declares, its place in <c>[storage] nodes</c> and how a
    /// link's ends are related cross whole, and where each thing beneath a
    /// focus stands is the runtime's layout, asked while the handle is open:
    /// by role, the receiving node on the path, Xmip Storage beneath it with
    /// the later-listed Storage node right of the first, and a node of the
    /// cluster laid out beneath its cluster, never at the top.
    /// </summary>
    [Fact]
    public void RolesPlacesAndRelationsCrossAndTheLayoutIsTheRuntimes()
    {
        string first = s_cluster.Nodes.First(node => s_cluster.Roles[Index(node)] == "storage");
        string later = s_cluster.Nodes.Last(node => s_cluster.Roles[Index(node)] == "storage");
        string text = $$"""
            node = "{{s_cluster.Scope}}"

            [topology]
            source = "a roll"

            [[topology.nodes]]
            id = "cluster"
            kind = "cluster"

            [[topology.nodes]]
            id = "node/{{s_receiver}}"
            parent = "cluster"
            kind = "node"
            roles = "receiving"

            [[topology.nodes]]
            id = "node/{{first}}"
            parent = "cluster"
            kind = "node"
            roles = "storage"
            place = 0

            [[topology.nodes]]
            id = "node/{{later}}"
            parent = "cluster"
            kind = "node"
            roles = "storage"
            place = 1

            [[topology.links]]
            id = "copy"
            from = "node/{{first}}"
            to = "node/{{later}}"
            relation = "copies-to"
            """;

        Assert.True(
            Publications.TryRead(text, out Publication? read, out string? refusal), refusal);
        TopologySnapshot drawn = read.Topology!;
        TopologyNode taker = drawn.Nodes.Single(node => node.Id == $"node/{s_receiver}");
        Assert.Equal(("receiving", null), (taker.Roles, taker.Place));
        Assert.Equal(1, drawn.Nodes.Single(node => node.Id == $"node/{later}").Place);
        TopologyNode top = drawn.Nodes.Single(node => node.Id == "cluster");
        Assert.Equal(("", null), (top.Roles, top.Place));
        Assert.Equal(TopologyRelation.CopiesTo, Assert.Single(drawn.Links).Relation);

        TopologyPlace cluster = Assert.Single(drawn.PlacesAt(null));
        Assert.Equal("cluster", cluster.Id);
        IReadOnlyList<TopologyPlace> beneath = drawn.PlacesAt("cluster");
        Assert.Equal(3, beneath.Count);
        TopologyPlace take = beneath.Single(place => place.Id == taker.Id);
        TopologyPlace store = beneath.Single(place => place.Id == $"node/{first}");
        TopologyPlace standby = beneath.Single(place => place.Id == $"node/{later}");
        Assert.Equal(
            (TopologyBand.Path, TopologyColumn.Receiving), (take.Band, take.Column));
        Assert.Equal(
            (TopologyBand.Storage, TopologyColumn.Spanning), (store.Band, store.Column));
        Assert.Equal(TopologyBand.Storage, standby.Band);
        Assert.True(take.Y < store.Y, "Xmip Storage stands beneath the path");
        Assert.True(store.X < standby.X, "a standby stands right of its primary");
        Assert.All(beneath, place => Assert.InRange(place.X, 0D, 1D));
        Assert.All(beneath, place => Assert.InRange(place.Y, 0D, 1D));
        Assert.Empty(drawn.PlacesAt($"node/{s_receiver}"));
    }

    private static int Index(string node)
    {
        return s_cluster.Nodes.ToList().IndexOf(node);
    }

    [Fact]
    public void ACurveCrossesPointByPointAndAStrangerIsRefused()
    {
        string text = $$"""
            node = "{{s_node}}"

            [[points]]
            counted = "bytes"
            observed_unix_nanos = 1000000000
            value = 1024

            [[points]]
            counted = "throughput"
            value = 1
            """;

        Assert.True(
            Publications.TryCurve(
                text, out IReadOnlyList<MeasurementRecord>? points, out string? refusal),
            refusal);
        MeasurementRecord point = Assert.Single(points);
        Assert.Equal((s_node, Counted.Bytes, 1024UL), (point.Scope, point.Counted, point.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch.AddSeconds(1), point.Observed);
        Assert.False(Publications.TryCurve("points = 3", out _, out refusal));
        Assert.NotEmpty(refusal);
        Assert.True(Publications.TryCurve(string.Empty, out points, out refusal), refusal);
        Assert.Empty(points);
    }
}
