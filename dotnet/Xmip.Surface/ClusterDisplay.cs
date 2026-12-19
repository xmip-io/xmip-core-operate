using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The cluster's Monitor and Topology exclude operation-only nodes. Access
/// to the cluster is a caller's credential, not an edge in its message path
/// (ADR-0052, amendment 2026-12-15).
/// </summary>
public sealed class ClusterDisplay
{
    private readonly HashSet<string> _hidden = [with(StringComparer.Ordinal)];

    /// <summary>Read the declared roles, never a node's name.</summary>
    public ClusterDisplay(IOperatorSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);

        foreach (string scope in surface.NodeScopes())
        {
            if (OperationOnly(surface.Capability(ScopeTree.Node(scope))))
            {
                _hidden.Add(scope);
            }
        }

        // A topology can carry roles even where no capability record was
        // published. Read that declaration through the same runtime parser.
        foreach (TopologyNode node in surface.Topology().Nodes)
        {
            if (node.Kind != TopologyNodeKind.Node || node.Roles.Length == 0)
            {
                continue;
            }

            string name = ScopeTree.Node(node.Scope);
            if (OperationOnly(NodeCapability.Started($"{name}={node.Roles}")))
            {
                _hidden.Add(node.Scope);
            }
        }
    }

    private static bool OperationOnly(NodeCapability capability) =>
        capability.Refusal.Length == 0
        && (capability.Roles.Contains("operational") || capability.Roles.Contains("monitoring"))
        && capability.Stages.Count == 0 && !capability.Roles.Contains("storage");

    /// <summary>Whether a scope belongs in the displayed cluster.</summary>
    public bool Shows(string scope) => !_hidden.Any(hidden => ScopeTree.Beneath(scope, hidden));

    /// <summary>Control-plane access is not a message-path relationship.</summary>
    public static bool ShowsRelation(TopologyRelation relation) => relation is not
        (TopologyRelation.Operates or TopologyRelation.Monitors
            or TopologyRelation.OperatesAndMonitors);

    /// <summary>
    /// The common grouping scope between a cluster and its named nodes,
    /// where one exists. A node's own publication must never drill above itself.
    /// </summary>
    public static string? NodeGroup(string root, IReadOnlyList<string> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        if (nodes.Count == 0)
        {
            return null;
        }

        string parent = ScopeTree.Parent(nodes[0]);
        return parent != root && ScopeTree.Beneath(parent, root)
            && nodes.All(node => ScopeTree.Parent(node) == parent) ? parent : null;
    }

    /// <summary>
    /// The health tree without hidden nodes, so their leaves cannot affect
    /// the banner, drill, counts or attention list. Figures are still read
    /// from the surface; this index is used for health and navigation only.
    /// </summary>
    public ScopeIndex HealthIndex(ScopeIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);

        return _hidden.Count == 0 ? index : ScopeIndex.Build(
            index.Health(ScopeTree.Root).Where(record => Shows(record.Scope)
                && !_hidden.Any(hidden => ScopeTree.Beneath(hidden, record.Scope))),
            [], index.Revision, index.Source);
    }

    /// <summary>Remove hidden nodes, their children and all incident links.</summary>
    public TopologySnapshot Topology(TopologySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        HashSet<string> hidden =
        [with(StringComparer.Ordinal), .. snapshot.Nodes.Where(node => !Shows(node.Scope)
            || (node.Kind == TopologyNodeKind.Node && node.Roles.Length > 0
                && OperationOnly(NodeCapability.Started(
                    $"{ScopeTree.Node(node.Scope)}={node.Roles}"))))
            .Select(node => node.Id)];
        bool changed;
        do
        {
            changed = false;
            foreach (TopologyNode node in snapshot.Nodes)
            {
                if (node.ParentId is { } parent && hidden.Contains(parent))
                {
                    changed |= hidden.Add(node.Id);
                }
            }
        }
        while (changed);

        return snapshot with
        {
            Nodes = [.. snapshot.Nodes.Where(node => !hidden.Contains(node.Id))],
            Links = [.. snapshot.Links.Where(link =>
                ShowsRelation(link.Relation)
                && !hidden.Contains(link.From) && !hidden.Contains(link.To))],
            Places = snapshot.Places?.ToDictionary(pair => pair.Key,
                pair => (IReadOnlyList<TopologyPlace>)
                    [.. pair.Value.Where(place => !hidden.Contains(place.Id))],
                StringComparer.Ordinal),
            Paths = snapshot.Paths?.Where(pair => Shows(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
        };
    }
}
