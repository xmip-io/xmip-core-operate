using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// A pattern applied to a publication: what a view shows, what it says, and
/// what it never hides. The three views of the web GUI narrow through this one
/// object, so a filter cannot mean one thing on the monitor and another in the
/// tree (ADR-0052 clause 1).
/// </summary>
public sealed class ScopeFilterTest
{
    private static readonly DateTimeOffset s_now = new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's nodes by what each declares, and their scopes.
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_processor = s_cluster.WithRole("work-processing");
    private static readonly string s_sender = s_cluster.WithRole("sending");
    private static readonly string s_nodes = $"{s_cluster.Scope}/node";
    private static readonly string s_receiving = $"{s_nodes}/{s_receiver}";
    private static readonly string s_sending = $"{s_nodes}/{s_sender}";

    private static readonly HealthRecord[] s_leaves =
    [
        new($"{s_receiving}/ReceiveLocation/tcp", HealthState.Fine, 0, "", s_now),
        new($"{s_receiving}/ReceiveLocation/file", HealthState.Stressed, 55, "slow", s_now),
        new($"{s_nodes}/{s_processor}/Subscription/json", HealthState.Fine, 0, "", s_now),
        new($"{s_sending}/SendPort/tcp", HealthState.Done, 90, "refused", s_now),
    ];

    private static ScopeIndex Index()
    {
        return ScopeIndex.Build(s_leaves, [], 1, "a test wrote these");
    }

    [Fact]
    public void NoPatternShowsEverythingAndSaysNothing()
    {
        ScopeFilter filter = ScopeFilter.Over(Index(), "   ");

        Assert.False(filter.Filtering);
        Assert.Equal(string.Empty, filter.Said);
        Assert.All(s_leaves, leaf => Assert.True(filter.Shows(leaf.Scope)));
        Assert.Equal(4, filter.Only(s_leaves).Count);
    }

    [Fact]
    public void AMatchShowsThePathDownToItAndEverythingBeneathIt()
    {
        ScopeFilter filter = ScopeFilter.Over(Index(), s_receiving);

        Assert.True(filter.IsMatch(s_receiving));
        Assert.True(filter.Shows(s_receiving));

        // On the way down: without these the match could not be reached.
        Assert.True(filter.Shows(ScopeTree.Root));
        Assert.True(filter.Shows(s_cluster.Scope));
        Assert.True(filter.Shows(s_nodes));

        // Beneath it: a node that matched shows what it holds.
        Assert.True(filter.Shows($"{s_receiving}/ReceiveLocation/file"));

        // And nothing else.
        Assert.False(filter.Shows(s_sending));
        Assert.False(filter.Shows($"{s_sending}/SendPort/tcp"));

        // A flat list asks a narrower question: what stands on the way to a
        // match is a row of the tree, and is not itself part of the answer.
        Assert.False(filter.Holds(s_nodes));
        Assert.True(filter.Holds($"{s_receiving}/ReceiveLocation/file"));
    }

    [Fact]
    public void AWildcardNarrowsToWhatItNames()
    {
        ScopeFilter filter = ScopeFilter.Over(Index(), "*/SendPort/*");

        Assert.Equal(1, filter.Matched);
        Assert.Equal(
            [$"{s_sending}/SendPort/tcp"],
            filter.Only(s_leaves).Select(record => record.Scope));
        Assert.Contains("1 of ", filter.Said, StringComparison.Ordinal);
        Assert.Contains("*/SendPort/*", filter.Said, StringComparison.Ordinal);
    }

    /// <summary>
    /// A pattern that names nothing says so, in the estate's words. An empty
    /// page reads as a healthy estate, and that is the failure this sentence
    /// exists to prevent.
    /// </summary>
    [Fact]
    public void APatternThatMatchesNothingIsRefusedInWords()
    {
        string nothing = $"{s_receiving}-absent*";
        ScopeFilter filter = ScopeFilter.Over(Index(), nothing);

        Assert.True(filter.Filtering);
        Assert.Equal(0, filter.Matched);
        Assert.StartsWith("REFUSED", filter.Said, StringComparison.Ordinal);
        Assert.Contains(nothing, filter.Said, StringComparison.Ordinal);
        Assert.Contains("scope(s) published", filter.Said, StringComparison.Ordinal);
        Assert.Empty(filter.Only(s_leaves));
    }

    [Fact]
    public void TheBranchesAViewShowsAreTheOnesOnTheWayOrBeneath()
    {
        ScopeIndex index = Index();
        ScopeFilter filter = ScopeFilter.Over(index, $"*/{s_sender}");
        IReadOnlyList<Branch> nodes = filter.Only(index.Branches(s_nodes));

        Assert.Equal([s_sender], nodes.Select(branch => branch.Label));
        Assert.Equal(3, index.Branches(s_nodes).Count);
    }

    /// <summary>
    /// The topology filters its nodes, and a link is drawn only where both of
    /// its ends are still there: a line to something hidden points at nothing.
    /// </summary>
    [Fact]
    public void TheTopologyKeepsALinkOnlyWhereBothEndsAreShown()
    {
        TopologySnapshot snapshot = new(
            [
                Node("c", null, s_cluster.Name, s_cluster.Scope),
                Node("r", "c", s_receiver, s_receiving),
                Node("p", "c", s_processor, $"{s_nodes}/{s_processor}"),
            ],
            [Link("r-p", "r", "p")],
            s_now,
            "a test wrote this");

        TopologySnapshot whole = ScopeFilter.None.Only(snapshot);
        Assert.Equal(3, whole.Nodes.Count);
        Assert.Single(whole.Links);

        TopologySnapshot narrowed = ScopeFilter.Over(Index(), $"*/{s_receiver}").Only(snapshot);

        // The cluster stands: it is the way down to the receiving node.
        Assert.Equal([s_cluster.Name, s_receiver], narrowed.Nodes.Select(node => node.Label));
        Assert.Empty(narrowed.Links);
    }

    private static TopologyNode Node(string id, string? parent, string label, string scope)
    {
        return new TopologyNode(
            id, parent, label, TopologyNodeKind.Node, scope,
            HealthState.Fine, TopologyOrigin.Both, 0D, 0D, string.Empty);
    }

    private static CommunicationLink Link(string id, string from, string to)
    {
        return new CommunicationLink(
            id, from, to, CommunicationPattern.SendReceive, TopologyOrigin.Observed,
            "handoff", HealthState.Fine, 1UL, 1D, 1D, 1D, 0U, string.Empty);
    }
}
