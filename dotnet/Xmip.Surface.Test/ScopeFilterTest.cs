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
    private static readonly DateTimeOffset Now = new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    private static readonly TestCluster Cluster = TestCluster.Read();

    // The test cluster's nodes by what each declares, and their scopes.
    private static readonly string Receiver = Cluster.WithRole("receiving");
    private static readonly string Processor = Cluster.WithRole("work-processing");
    private static readonly string Sender = Cluster.WithRole("sending");
    private static readonly string Nodes = $"{Cluster.Scope}/node";
    private static readonly string Receiving = $"{Nodes}/{Receiver}";
    private static readonly string Sending = $"{Nodes}/{Sender}";

    private static readonly HealthRecord[] Leaves =
    [
        new($"{Receiving}/ReceiveLocation/tcp", HealthState.Fine, 0, "", Now),
        new($"{Receiving}/ReceiveLocation/file", HealthState.Stressed, 55, "slow", Now),
        new($"{Nodes}/{Processor}/Subscription/json", HealthState.Fine, 0, "", Now),
        new($"{Sending}/SendPort/tcp", HealthState.Done, 90, "refused", Now),
    ];

    private static ScopeIndex Index()
    {
        return ScopeIndex.Build(Leaves, [], 1, "a test wrote these");
    }

    [Fact]
    public void NoPatternShowsEverythingAndSaysNothing()
    {
        ScopeFilter filter = ScopeFilter.Over(Index(), "   ");

        Assert.False(filter.Filtering);
        Assert.Equal(string.Empty, filter.Said);
        Assert.All(Leaves, leaf => Assert.True(filter.Shows(leaf.Scope)));
        Assert.Equal(4, filter.Only(Leaves).Count);
    }

    [Fact]
    public void AMatchShowsThePathDownToItAndEverythingBeneathIt()
    {
        ScopeFilter filter = ScopeFilter.Over(Index(), Receiving);

        Assert.True(filter.IsMatch(Receiving));
        Assert.True(filter.Shows(Receiving));

        // On the way down: without these the match could not be reached.
        Assert.True(filter.Shows(ScopeTree.Root));
        Assert.True(filter.Shows(Cluster.Scope));
        Assert.True(filter.Shows(Nodes));

        // Beneath it: a node that matched shows what it holds.
        Assert.True(filter.Shows($"{Receiving}/ReceiveLocation/file"));

        // And nothing else.
        Assert.False(filter.Shows(Sending));
        Assert.False(filter.Shows($"{Sending}/SendPort/tcp"));

        // A flat list asks a narrower question: what stands on the way to a
        // match is a row of the tree, and is not itself part of the answer.
        Assert.False(filter.Holds(Nodes));
        Assert.True(filter.Holds($"{Receiving}/ReceiveLocation/file"));
    }

    [Fact]
    public void AWildcardNarrowsToWhatItNames()
    {
        ScopeFilter filter = ScopeFilter.Over(Index(), "*/SendPort/*");

        Assert.Equal(1, filter.Matched);
        Assert.Equal(
            [$"{Sending}/SendPort/tcp"],
            filter.Only(Leaves).Select(record => record.Scope));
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
        string nothing = $"{Receiving}-absent*";
        ScopeFilter filter = ScopeFilter.Over(Index(), nothing);

        Assert.True(filter.Filtering);
        Assert.Equal(0, filter.Matched);
        Assert.StartsWith("REFUSED", filter.Said, StringComparison.Ordinal);
        Assert.Contains(nothing, filter.Said, StringComparison.Ordinal);
        Assert.Contains("scope(s) published", filter.Said, StringComparison.Ordinal);
        Assert.Empty(filter.Only(Leaves));
    }

    [Fact]
    public void TheBranchesAViewShowsAreTheOnesOnTheWayOrBeneath()
    {
        ScopeIndex index = Index();
        ScopeFilter filter = ScopeFilter.Over(index, $"*/{Sender}");
        IReadOnlyList<Branch> nodes = filter.Only(index.Branches(Nodes));

        Assert.Equal([Sender], nodes.Select(branch => branch.Label));
        Assert.Equal(3, index.Branches(Nodes).Count);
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
                Node("c", null, Cluster.Name, Cluster.Scope),
                Node("r", "c", Receiver, Receiving),
                Node("p", "c", Processor, $"{Nodes}/{Processor}"),
            ],
            [Link("r-p", "r", "p")],
            Now,
            "a test wrote this");

        TopologySnapshot whole = ScopeFilter.None.Only(snapshot);
        Assert.Equal(3, whole.Nodes.Count);
        Assert.Single(whole.Links);

        TopologySnapshot narrowed = ScopeFilter.Over(Index(), $"*/{Receiver}").Only(snapshot);

        // The cluster stands: it is the way down to the receiving node.
        Assert.Equal([Cluster.Name, Receiver], narrowed.Nodes.Select(node => node.Label));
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
