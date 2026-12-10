using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The snapshot surface over a System Tests cluster as a roll publishes one
/// since 2026-09-19: the run says what it was started with, the topology is
/// cluster, nodes, stages and endpoints with the handoffs between the nodes,
/// and the nodes' rollup is the record of the branch they hang under.
/// </summary>
public sealed class ClusterSnapshotTest
{
    private static readonly string s_fixture =
        Path.Combine(AppContext.BaseDirectory, "Fixture", "cluster.xmip");

    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The fixture's nodes, found by what each declares in the test cluster.
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_processor = s_cluster.WithRole("work-processing");
    private static readonly string s_sender = s_cluster.WithRole("sending");

    /// <summary>The run line the cluster fixture publishes, node by node with
    /// what each was started with.</summary>
    private static readonly string s_line =
        $"RoundTrip · {s_cluster.Name} · nodes {s_receiver}=receiving "
        + $"{s_processor}=work-processing+sending {s_sender}=sending · Node capabilities "
        + $"{s_receiver}=online · realistic";

    /// <summary>The fixture's three nodes in ordinal order, the order every
    /// list of them is answered in.</summary>
    private static string[] Ordered => [.. new[] { s_receiver, s_processor, s_sender }.Order(
        StringComparer.Ordinal)];

    /// <summary>The cluster fixture is the test cluster's (ADR-0056, amendment
    /// 2026-10-03): its <c>[run]</c> names the test cluster and only nodes the
    /// test cluster configures, so a name a test takes from
    /// <see cref="TestCluster"/> is one the fixture publishes.</summary>
    [Fact]
    public void TheClusterFixtureIsTheTestClustersOwn()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        RunHeader run = snapshot.Run();

        Assert.Equal(s_cluster.Name, run.Cluster);
        Assert.NotEmpty(run.Nodes);
        Assert.All(run.Nodes, node => Assert.Contains(node, s_cluster.Nodes));
    }

    [Fact]
    public void TheRunSaysWhatItWasStartedWith()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        RunHeader run = snapshot.Run();

        Assert.True(run.Said);
        Assert.Equal(s_cluster.Name, run.Cluster);
        Assert.Equal(["RoundTrip"], run.Tests);
        Assert.Equal([s_receiver, s_processor, s_sender], run.Nodes);
        Assert.Equal(
            [
                $"{s_receiver}=receiving",
                $"{s_processor}=work-processing+sending",
                $"{s_sender}=sending",
            ],
            run.Roles);
        Assert.Equal([$"{s_receiver}=online"], run.Capabilities);
        Assert.Equal(s_line, run.Line());
    }

    [Fact]
    public void ASnapshotWithNoRunTableSaysNothingOfItsRun()
    {
        string plain = Path.Combine(AppContext.BaseDirectory, "Fixture", "snapshot.xmip");
        using SnapshotOperator snapshot = new(plain);
        RunHeader run = snapshot.Run();

        Assert.False(run.Said);
        Assert.Equal(string.Empty, run.Line());
        Assert.Equal(
            $"{s_cluster.Name} · no nodes · calm",
            new RunHeader(s_cluster.Name, [], [], [], [], "calm").Line());

        // A publisher that says no roles leaves the names bare, and the
        // line is what it always was.
        Assert.Equal(
            $"Filing · {s_cluster.Name} · nodes {s_receiver} · no Node capability · harsh",
            new RunHeader(s_cluster.Name, ["Filing"], [s_receiver], [], [], "harsh").Line());
        Assert.Equal(NodeCapability.None, run.Capability(s_receiver));

        // A run that found a node on a machine of its own says which, and
        // that the rest are simulated (ADR-0028, amendment 2026-10-21).
        Assert.Equal(
            $"Filing · {s_cluster.Name} · nodes {s_receiver} · no Node capability · "
                + $"real {s_receiver}, "
                + "the rest simulated · harsh",
            new RunHeader(
                s_cluster.Name, ["Filing"], [s_receiver], [], [], "harsh", [s_receiver])
                .Line());
    }

    [Fact]
    public void ANodeDeclaresWhatItCanDoAndTheSurfaceAnswersForIt()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        IOperatorSurface surface = snapshot;

        // What the node published wins, and it carries the two kinds this rig
        // does not model in the publisher's own words (ADR-0056).
        NodeCapability received = surface.Capability(s_receiver);
        Assert.True(received.Said);
        Assert.True(received.Published);
        Assert.Equal(["receiving"], received.Roles);
        Assert.Equal(["online"], received.Capabilities);
        Assert.Equal("receiving · online", received.Line());
        Assert.Contains(
            "authentication and runtime capability are not modeled",
            received.Evidence,
            StringComparison.Ordinal);

        // Two roles, in declaration order however the record writes them,
        // and a role is not what the node happened to serve this round.
        NodeCapability both = surface.Capability(s_processor);
        Assert.Equal(["work-processing", "sending"], both.Roles);
        Assert.Equal(["process", "send"], both.Stages);
        Assert.Equal("work-processing+sending", both.Words);
        Assert.Equal("work-processing+sending · no Node capability", both.Line());

        Assert.Equal(Ordered, surface.Index().Capabilities().Select(one => one.Node));
        Assert.False(surface.Capability($"{s_receiver}-absent").Said);
    }

    [Fact]
    public void ANodeThatPublishedNothingFallsBackToWhatTheRunStartedItWith()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        RunHeader run = snapshot.Run();
        NodeCapability started = run.Capability(s_processor);

        Assert.False(started.Published);
        Assert.Equal("what the run started it with", started.Origin);
        Assert.Equal(["work-processing", "sending"], started.Roles);
        Assert.Equal(["online"], run.Capability(s_receiver).Capabilities);
        Assert.Equal(NodeCapability.None, run.Capability($"{s_receiver}-absent"));

        // A node started with no role of its own is named alone in [run], and
        // declaring none is a choice said in words, never an absence.
        NodeCapability whole = NodeCapability.Started(s_receiver);
        Assert.True(whole.Said);
        Assert.Empty(whole.Roles);
        Assert.Equal("no role · no Node capability", whole.Line());
        Assert.Equal(
            "no role · no Node capability",
            Capability("declares no role; no Node capability; x").Line());
        Assert.Empty(Capability("alive").Roles);

        // The three stage roles stay three, in path order, and serve every stage.
        NodeCapability every =
            NodeCapability.Started($"{s_sender}=sending+receiving+work-processing");
        Assert.Equal(["receiving", "work-processing", "sending"], every.Roles);
        Assert.Equal(ScopeTree.Stages, every.Stages);
        Assert.Equal(7, NodeCapability.RoleWords.Count);
        Assert.Equal("storage", NodeCapability.RoleWords[^1]);
    }

    /// <summary>
    /// The surface reads a declaration by the node crate's rule
    /// (<c>node::NodeRole::declared</c>, called in the runtime and tested
    /// there): what it takes out of a node's evidence or a <c>[run]</c> entry
    /// is handed to that rule, and a refused declaration carries the rule's
    /// own sentence, never the words that were known (open problem 25, row i).
    /// </summary>
    [Fact]
    public void ADeclarationReadsByTheNodesRuleAndARefusalIsCarriedWhole()
    {
        NodeCapability lower =
            Capability("declares sending,receiving; Node capabilities online, erp-direct; x");
        Assert.Equal(s_receiver, lower.Node);
        Assert.Equal(["receiving", "sending"], lower.Roles);
        Assert.Equal(["online", "erp-direct"], lower.Capabilities);
        Assert.Equal("receiving+sending · online, erp-direct", lower.Line());
        Assert.Empty(lower.Refusal);

        NodeCapability cased =
            Capability("declares Sending,RECEIVING; Node capabilities online; x");
        Assert.Empty(cased.Roles);
        Assert.Equal(Refusal("Sending,RECEIVING"), cased.Refusal);
        Assert.StartsWith("REFUSED:", cased.Refusal, StringComparison.Ordinal);
        Assert.NotEmpty(NodeCapability.Started($"{s_processor}=Work-Processing").Refusal);
        Assert.NotEmpty(NodeCapability.Started($"{s_processor}=processing").Refusal);
        Assert.NotEmpty(NodeCapability.Started($"{s_processor}=process").Refusal);

        string refused = Refusal("receiving,relay+hold");

        NodeCapability published =
            Capability("declares receiving,relay+hold; no Node capability; x");
        Assert.Empty(published.Roles);
        Assert.Equal(refused, published.Refusal);
        Assert.Equal(refused, published.Line());

        NodeCapability started = NodeCapability.Started($"{s_processor}=receiving+relay+hold");
        Assert.Empty(started.Roles);
        Assert.Equal(refused, started.Refusal);
    }

    /// <summary>
    /// Only the record a node publishes at its own <c>capability</c> scope is
    /// a declaration; where that is, is <c>observe::capability</c>'s, called in
    /// the runtime, and a record anywhere else declares nothing.
    /// </summary>
    [Fact]
    public void OnlyTheRecordAtANodesCapabilityScopeIsItsDeclaration()
    {
        const string Said = "declares sending; Node capabilities online; x";
        Assert.Null(NodeCapability.Declared(
            $"{s_cluster.Scope}/node/{s_receiver}/receive/tcp", Said));
        // The root's own capability scope names no node.
        Assert.Null(NodeCapability.Declared($"{ScopeTree.Root}capability", Said));
        Assert.Equal(s_receiver, Capability(Said).Node);
    }

    // The capability record the receiving node publishes, with this evidence.
    private static NodeCapability Capability(string evidence)
    {
        return NodeCapability.Declared($"{s_cluster.Scope}/node/{s_receiver}/capability", evidence)
            ?? throw new InvalidOperationException("a capability record reads as one");
    }

    private static string Refusal(string words)
    {
        return RuntimeLibrary.Rules.TryDeclared(words, out _, out string? refusal)
            ? string.Empty
            : refusal;
    }

    /// <summary>
    /// A cluster's nodes are what its publisher draws as nodes, three here,
    /// never the one scope beneath the root that is the cluster itself — the
    /// Monitor said "1 node(s)" over this fixture until 2026-09-25. A
    /// publication with no topology is a node's own, and its nodes are the
    /// scopes directly beneath the root.
    /// </summary>
    [Fact]
    public void TheNodesAreWhatThePublisherDrawsAsNodes()
    {
        using SnapshotOperator drawn = new(s_fixture);
        Assert.Equal(
            Ordered.Select(node => $"{s_cluster.Scope}/node/{node}"),
            ((IOperatorSurface)drawn).NodeScopes());

        // A node's own publication: its nodes stand directly beneath the root.
        string plain = Path.Combine(AppContext.BaseDirectory, "Fixture", "snapshot.xmip");
        using SnapshotOperator own = new(plain);

        Assert.Equal(
            Ordered.Select(node => ScopeTree.Root + node),
            ((IOperatorSurface)own).NodeScopes());
    }

    [Fact]
    public void TheTopologyIsClusterNodesStagesAndEndpoints()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        TopologySnapshot topology = snapshot.Topology();

        TopologyNode cluster = Assert.Single(topology.Nodes, node => node.ParentId is null);
        Assert.Equal(TopologyNodeKind.Cluster, cluster.Kind);
        Assert.Equal(s_cluster.Name, cluster.Label);
        Assert.Equal(s_cluster.Scope, cluster.Scope);

        Assert.Equal(
            Ordered,
            topology.Nodes
                .Where(node => node.Kind == TopologyNodeKind.Node)
                .Select(node => node.Label)
                .Order(StringComparer.Ordinal));
        Assert.All(
            topology.Nodes.Where(node => node.Kind == TopologyNodeKind.Node),
            node => Assert.Equal("cluster", node.ParentId));
        // The work processing node declared process and send, and both are drawn:
        // the send stage before it has reported on anything, as configured.
        Assert.Equal(
            new[]
            {
                $"node/{s_receiver}/receive", $"node/{s_processor}/process",
                $"node/{s_processor}/send", $"node/{s_sender}/send",
            }.Order(StringComparer.Ordinal),
            topology.Nodes
                .Where(node => node.Kind == TopologyNodeKind.Stage)
                .Select(node => node.Id)
                .Order(StringComparer.Ordinal));
        Assert.Equal(
            TopologyOrigin.Configured,
            Assert.Single(topology.Nodes, node => node.Id == $"node/{s_processor}/send").Origin);

        TopologyNode endpoint = Assert.Single(
            topology.Nodes, node => node.Id == $"node/{s_sender}/send/tcp");
        Assert.Equal(TopologyNodeKind.Endpoint, endpoint.Kind);
        Assert.Equal($"node/{s_sender}/send", endpoint.ParentId);
        Assert.Equal(HealthState.Stressed, endpoint.State);
    }

    [Fact]
    public void TheHandoffsLinkReceiveToProcessToSend()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        TopologySnapshot topology = snapshot.Topology();

        Assert.Equal(
            [
                ($"node/{s_receiver}/receive", $"node/{s_processor}/process", TopologyOrigin.Both,
                    6UL, 1.5D),
                ($"node/{s_processor}/process", $"node/{s_processor}/send",
                    TopologyOrigin.Configured,
                    0UL, 0D),
                ($"node/{s_processor}/process", $"node/{s_sender}/send", TopologyOrigin.Both,
                    6UL, 1.5D),
            ],
            topology.Links
                .Where(link => link.Protocol == "handoff")
                .Select(link => (link.From, link.To, link.Origin, link.Volume, link.Rate)));
        Assert.All(topology.Links, link =>
            Assert.Equal(CommunicationPattern.SendReceive, link.Pattern));
    }

    [Fact]
    public void EachDrawnThingIsAsActiveAsWhatItsLinksCarriedPerSecond()
    {
        // A drawn thing's activity is what moved through it per second over
        // its publisher's window (ADR-0052, amendment 2026-11-10): never
        // less than what the links into it or out of it carried, and the
        // cluster's never a share of its nodes alive. Until 2026-11-11 the
        // fixture said 1 for each node alive and 0 for every stage and Party.
        using SnapshotOperator snapshot = new(s_fixture);
        TopologySnapshot topology = snapshot.Topology();

        Assert.All(topology.Nodes, node =>
        {
            double inward = topology.Links
                .Where(link => link.To == node.Id)
                .Sum(link => link.Rate);
            double outward = topology.Links
                .Where(link => link.From == node.Id)
                .Sum(link => link.Rate);

            Assert.True(
                node.Activity >= Math.Max(inward, outward),
                $"{node.Id}: {node.Activity} against {inward} in and {outward} out");
        });
        double Activity(string id) => Assert.Single(topology.Nodes, node => node.Id == id).Activity;
        Assert.Equal(1.5D, Activity($"node/{s_receiver}/receive"));
        Assert.Equal(1.5D, Activity("cluster"));
        Assert.Equal(0D, Activity($"node/{s_receiver}/receive/tcp"));
    }

    [Fact]
    public void APartySendsIntoTheReceiveStagesAndTheSendStagesDeliverToOne()
    {
        // The owner, 2026-09-29: something is sending streams to a Xmip Node;
        // a Xmip Node sends streams to somethings. The kind crosses as the
        // header's value, and the side is said by the links.
        using SnapshotOperator snapshot = new(s_fixture);
        TopologySnapshot topology = snapshot.Topology();

        IReadOnlyList<TopologyNode> parties =
            [.. topology.Nodes.Where(node => node.Kind == TopologyNodeKind.Party)];
        Assert.Equal(
            ["party/receiving/party-x", "party/sending/party-x"],
            parties.Select(party => party.Id).Order(StringComparer.Ordinal));
        Assert.All(parties, party =>
        {
            Assert.Equal("party-x", party.Label);
            Assert.Equal("cluster", party.ParentId);
            Assert.Equal($"{s_cluster.Scope}/party/party-x", party.Scope);
        });
        Assert.Equal(
            HealthState.Holding,
            parties.Single(party => party.Id == "party/receiving/party-x").State);

        Assert.Equal(
            [
                ("party/sending/party-x", $"node/{s_receiver}/receive", TopologyOrigin.Both, 6UL,
                    HealthState.Fine),
                ($"node/{s_processor}/send", "party/receiving/party-x", TopologyOrigin.Configured,
                    0UL, HealthState.Working),
                ($"node/{s_sender}/send", "party/receiving/party-x", TopologyOrigin.Both, 6UL,
                    HealthState.Stressed),
            ],
            topology.Links
                .Where(link => link.Protocol != "handoff")
                .Select(link => (link.From, link.To, link.Origin, link.Volume, link.State)));
        Assert.Equal("party", English.Word(TopologyNodeKind.Party));
    }

    [Fact]
    public void TheNodesRollupIsTheRecordOfTheBranchAndNeverANodeBesideThem()
    {
        using SnapshotOperator snapshot = new(s_fixture);
        ScopeIndex index = snapshot.Index();

        Assert.Equal(
            Ordered,
            index.Branches($"{s_cluster.Scope}/node")
                .Select(branch => branch.Label)
                .Order(StringComparer.Ordinal));
        Assert.Equal(["node"], index.Branches(s_cluster.Scope).Select(branch => branch.Label));

        // The way to the problem ends at the leaf, not at the rollup above it.
        Assert.Equal(
            $"{s_cluster.Scope}/node/{s_sender}/send/tcp/json",
            index.Worst(s_cluster.Scope)?.Scope);
        Assert.Equal(HealthState.Holding, index.Rollup($"{s_cluster.Scope}/node"));
    }
}
