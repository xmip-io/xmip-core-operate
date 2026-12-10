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
    private static readonly string Fixture =
        Path.Combine(AppContext.BaseDirectory, "Fixture", "cluster.xmip");

    private static readonly TestCluster Cluster = TestCluster.Read();

    // The fixture's nodes, found by what each declares in the test cluster.
    private static readonly string Receiver = Cluster.WithRole("receiving");
    private static readonly string Processor = Cluster.WithRole("work-processing");
    private static readonly string Sender = Cluster.WithRole("sending");

    /// <summary>The run line the cluster fixture publishes, node by node with
    /// what each was started with.</summary>
    private static readonly string Line =
        $"RoundTrip · {Cluster.Name} · nodes {Receiver}=receiving "
        + $"{Processor}=work-processing+sending {Sender}=sending · Node capabilities "
        + $"{Receiver}=online · realistic";

    /// <summary>The fixture's three nodes in ordinal order, the order every
    /// list of them is answered in.</summary>
    private static string[] Ordered => [.. new[] { Receiver, Processor, Sender }.Order(
        StringComparer.Ordinal)];

    /// <summary>The cluster fixture is the test cluster's (ADR-0056, amendment
    /// 2026-10-03): its <c>[run]</c> names the test cluster and only nodes the
    /// test cluster configures, so a name a test takes from
    /// <see cref="TestCluster"/> is one the fixture publishes.</summary>
    [Fact]
    public void TheClusterFixtureIsTheTestClustersOwn()
    {
        RunHeader run = new SnapshotOperator(Fixture).Run();

        Assert.Equal(Cluster.Name, run.Cluster);
        Assert.NotEmpty(run.Nodes);
        Assert.All(run.Nodes, node => Assert.Contains(node, Cluster.Nodes));
    }

    [Fact]
    public void TheRunSaysWhatItWasStartedWith()
    {
        RunHeader run = new SnapshotOperator(Fixture).Run();

        Assert.True(run.Said);
        Assert.Equal(Cluster.Name, run.Cluster);
        Assert.Equal(["RoundTrip"], run.Tests);
        Assert.Equal([Receiver, Processor, Sender], run.Nodes);
        Assert.Equal(
            [$"{Receiver}=receiving", $"{Processor}=work-processing+sending", $"{Sender}=sending"],
            run.Roles);
        Assert.Equal([$"{Receiver}=online"], run.Capabilities);
        Assert.Equal(Line, run.Line());
    }

    [Fact]
    public void ASnapshotWithNoRunTableSaysNothingOfItsRun()
    {
        string plain = Path.Combine(AppContext.BaseDirectory, "Fixture", "snapshot.xmip");
        RunHeader run = new SnapshotOperator(plain).Run();

        Assert.False(run.Said);
        Assert.Equal(string.Empty, run.Line());
        Assert.Equal(
            $"{Cluster.Name} · no nodes · calm",
            new RunHeader(Cluster.Name, [], [], [], [], "calm").Line());

        // A publisher that says no roles leaves the names bare, and the
        // line is what it always was.
        Assert.Equal(
            $"Filing · {Cluster.Name} · nodes {Receiver} · no Node capability · harsh",
            new RunHeader(Cluster.Name, ["Filing"], [Receiver], [], [], "harsh").Line());
        Assert.Equal(NodeCapability.None, run.Capability(Receiver));

        // A run that found a node on a machine of its own says which, and
        // that the rest are simulated (ADR-0028, amendment 2026-10-21).
        Assert.Equal(
            $"Filing · {Cluster.Name} · nodes {Receiver} · no Node capability · real {Receiver}, "
                + "the rest simulated · harsh",
            new RunHeader(
                Cluster.Name, ["Filing"], [Receiver], [], [], "harsh", [Receiver])
                .Line());
    }

    [Fact]
    public void ANodeDeclaresWhatItCanDoAndTheSurfaceAnswersForIt()
    {
        IOperatorSurface surface = new SnapshotOperator(Fixture);

        // What the node published wins, and it carries the two kinds this rig
        // does not model in the publisher's own words (ADR-0056).
        NodeCapability received = surface.Capability(Receiver);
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
        NodeCapability both = surface.Capability(Processor);
        Assert.Equal(["work-processing", "sending"], both.Roles);
        Assert.Equal(["process", "send"], both.Stages);
        Assert.Equal("work-processing+sending", both.Words);
        Assert.Equal("work-processing+sending · no Node capability", both.Line());

        Assert.Equal(Ordered, surface.Index().Capabilities().Select(one => one.Node));
        Assert.False(surface.Capability($"{Receiver}-absent").Said);
    }

    [Fact]
    public void ANodeThatPublishedNothingFallsBackToWhatTheRunStartedItWith()
    {
        RunHeader run = new SnapshotOperator(Fixture).Run();
        NodeCapability started = run.Capability(Processor);

        Assert.False(started.Published);
        Assert.Equal("what the run started it with", started.Origin);
        Assert.Equal(["work-processing", "sending"], started.Roles);
        Assert.Equal(["online"], run.Capability(Receiver).Capabilities);
        Assert.Equal(NodeCapability.None, run.Capability($"{Receiver}-absent"));

        // A node started with no role of its own is named alone in [run], and
        // declaring none is a choice said in words, never an absence.
        NodeCapability whole = NodeCapability.Started(Receiver);
        Assert.True(whole.Said);
        Assert.Empty(whole.Roles);
        Assert.Equal("no role · no Node capability", whole.Line());
        Assert.Equal(
            "no role · no Node capability",
            Capability("declares no role; no Node capability; x").Line());
        Assert.Empty(Capability("alive").Roles);

        // The three stage roles stay three, in path order, and serve every stage.
        NodeCapability every =
            NodeCapability.Started($"{Sender}=sending+receiving+work-processing");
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
        Assert.Equal(Receiver, lower.Node);
        Assert.Equal(["receiving", "sending"], lower.Roles);
        Assert.Equal(["online", "erp-direct"], lower.Capabilities);
        Assert.Equal("receiving+sending · online, erp-direct", lower.Line());
        Assert.Empty(lower.Refusal);

        NodeCapability cased =
            Capability("declares Sending,RECEIVING; Node capabilities online; x");
        Assert.Empty(cased.Roles);
        Assert.Equal(Refusal("Sending,RECEIVING"), cased.Refusal);
        Assert.StartsWith("REFUSED:", cased.Refusal, StringComparison.Ordinal);
        Assert.NotEmpty(NodeCapability.Started($"{Processor}=Work-Processing").Refusal);
        Assert.NotEmpty(NodeCapability.Started($"{Processor}=processing").Refusal);
        Assert.NotEmpty(NodeCapability.Started($"{Processor}=process").Refusal);

        string refused = Refusal("receiving,relay+hold");

        NodeCapability published =
            Capability("declares receiving,relay+hold; no Node capability; x");
        Assert.Empty(published.Roles);
        Assert.Equal(refused, published.Refusal);
        Assert.Equal(refused, published.Line());

        NodeCapability started = NodeCapability.Started($"{Processor}=receiving+relay+hold");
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
            $"{Cluster.Scope}/node/{Receiver}/ReceiveLocation/tcp", Said));
        // The root's own capability scope names no node.
        Assert.Null(NodeCapability.Declared($"{ScopeTree.Root}capability", Said));
        Assert.Equal(Receiver, Capability(Said).Node);
    }

    // The capability record the receiving node publishes, with this evidence.
    private static NodeCapability Capability(string evidence)
    {
        return NodeCapability.Declared($"{Cluster.Scope}/node/{Receiver}/capability", evidence)
            ?? throw new InvalidOperationException("a capability record reads as one");
    }

    private static string Refusal(string words)
    {
        RuntimeLibrary.Rules.Declared(words, out string refusal);

        return refusal;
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
        Assert.Equal(
            Ordered.Select(node => $"{Cluster.Scope}/node/{node}"),
            ((IOperatorSurface)new SnapshotOperator(Fixture)).NodeScopes());

        // A node's own publication: its nodes stand directly beneath the root.
        string plain = Path.Combine(AppContext.BaseDirectory, "Fixture", "snapshot.xmip");

        Assert.Equal(
            Ordered.Select(node => ScopeTree.Root + node),
            ((IOperatorSurface)new SnapshotOperator(plain)).NodeScopes());
    }

    [Fact]
    public void TheTopologyIsClusterNodesStagesAndEndpoints()
    {
        TopologySnapshot topology = new SnapshotOperator(Fixture).Topology();

        TopologyNode cluster = Assert.Single(topology.Nodes, node => node.ParentId is null);
        Assert.Equal(TopologyNodeKind.Cluster, cluster.Kind);
        Assert.Equal(Cluster.Name, cluster.Label);
        Assert.Equal(Cluster.Scope, cluster.Scope);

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
                $"node/{Receiver}/receive", $"node/{Processor}/process",
                $"node/{Processor}/send", $"node/{Sender}/send",
            }.Order(StringComparer.Ordinal),
            topology.Nodes
                .Where(node => node.Kind == TopologyNodeKind.Stage)
                .Select(node => node.Id)
                .Order(StringComparer.Ordinal));
        Assert.Equal(
            TopologyOrigin.Configured,
            Assert.Single(topology.Nodes, node => node.Id == $"node/{Processor}/send").Origin);

        TopologyNode endpoint = Assert.Single(
            topology.Nodes, node => node.Id == $"node/{Sender}/send/tcp");
        Assert.Equal(TopologyNodeKind.Endpoint, endpoint.Kind);
        Assert.Equal($"node/{Sender}/send", endpoint.ParentId);
        Assert.Equal(HealthState.Stressed, endpoint.State);
        // The id keeps the stage word; the scope names the kind (ADR-0027,
        // amendment 2026-12-09).
        Assert.Equal($"{Cluster.Scope}/node/{Sender}/SendPort/tcp", endpoint.Scope);
    }

    [Fact]
    public void TheHandoffsLinkReceiveToProcessToSend()
    {
        TopologySnapshot topology = new SnapshotOperator(Fixture).Topology();

        Assert.Equal(
            [
                ($"node/{Receiver}/receive", $"node/{Processor}/process", TopologyOrigin.Both,
                    6UL, 1.5D),
                ($"node/{Processor}/process", $"node/{Processor}/send", TopologyOrigin.Configured,
                    0UL, 0D),
                ($"node/{Processor}/process", $"node/{Sender}/send", TopologyOrigin.Both,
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
        TopologySnapshot topology = new SnapshotOperator(Fixture).Topology();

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
        Assert.Equal(1.5D, Activity($"node/{Receiver}/receive"));
        Assert.Equal(1.5D, Activity("cluster"));
        Assert.Equal(0D, Activity($"node/{Receiver}/receive/tcp"));
    }

    [Fact]
    public void APartySendsIntoTheReceiveStagesAndTheSendStagesDeliverToOne()
    {
        // The owner, 2026-09-29: something is sending streams to a Xmip Node;
        // a Xmip Node sends streams to somethings. The kind crosses as the
        // header's value, and the side is said by the links.
        TopologySnapshot topology = new SnapshotOperator(Fixture).Topology();

        IReadOnlyList<TopologyNode> parties =
            [.. topology.Nodes.Where(node => node.Kind == TopologyNodeKind.Party)];
        Assert.Equal(
            ["party/receiving/party-x", "party/sending/party-x"],
            parties.Select(party => party.Id).Order(StringComparer.Ordinal));
        Assert.All(parties, party =>
        {
            Assert.Equal("party-x", party.Label);
            Assert.Equal("cluster", party.ParentId);
            Assert.Equal($"{Cluster.Scope}/party/party-x", party.Scope);
        });
        Assert.Equal(
            HealthState.Holding,
            parties.Single(party => party.Id == "party/receiving/party-x").State);

        Assert.Equal(
            [
                ("party/sending/party-x", $"node/{Receiver}/receive", TopologyOrigin.Both, 6UL,
                    HealthState.Fine),
                ($"node/{Processor}/send", "party/receiving/party-x", TopologyOrigin.Configured,
                    0UL, HealthState.Working),
                ($"node/{Sender}/send", "party/receiving/party-x", TopologyOrigin.Both, 6UL,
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
        ScopeIndex index = new SnapshotOperator(Fixture).Index();

        Assert.Equal(
            Ordered,
            index.Branches($"{Cluster.Scope}/node")
                .Select(branch => branch.Label)
                .Order(StringComparer.Ordinal));
        Assert.Equal(["node"], index.Branches(Cluster.Scope).Select(branch => branch.Label));

        // The way to the problem ends at the leaf, not at the rollup above it.
        Assert.Equal(
            $"{Cluster.Scope}/node/{Sender}/SendPort/tcp/json", index.Worst(Cluster.Scope)?.Scope);
        Assert.Equal(HealthState.Holding, index.Rollup($"{Cluster.Scope}/node"));
    }
}
