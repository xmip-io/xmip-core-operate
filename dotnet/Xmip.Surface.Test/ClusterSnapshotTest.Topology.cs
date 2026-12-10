using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

// The topology the cluster fixture publishes: its nodes, stages, endpoints
// and Parties, the links between them, and the rollup of its nodes.
public sealed partial class ClusterSnapshotTest
{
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
        // The id keeps the stage word; the scope names the kind (ADR-0027,
        // amendment 2026-12-09).
        Assert.Equal($"{s_cluster.Scope}/node/{s_sender}/SendPort/tcp", endpoint.Scope);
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
            $"{s_cluster.Scope}/node/{s_sender}/SendPort/tcp/json",
            index.Worst(s_cluster.Scope)?.Scope);
        Assert.Equal(HealthState.Holding, index.Rollup($"{s_cluster.Scope}/node"));
    }
}
