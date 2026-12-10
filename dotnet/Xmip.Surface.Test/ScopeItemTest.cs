using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// Which rows a selection names and in what order, once for
/// <c>xmip show</c> and <c>Get-XmipScope</c>: a scope exists when health
/// was recorded at or beneath it or it has a figure, and a wildcard's rows
/// come worst first. Until 2026-09-27 the cmdlet held both rules and the
/// command line neither.
/// </summary>
public sealed class ScopeItemTest
{
    private static readonly DateTimeOffset s_now = new(2026, 9, 11, 12, 0, 0, TimeSpan.Zero);

    private static readonly TestCluster s_test = TestCluster.Read();

    // Three nodes of the test cluster as scopes; the sending one is stressed.
    private static readonly string s_nodes = $"{s_test.Scope}/node";
    private static readonly string s_receiving = $"{s_nodes}/{s_test.WithRole("receiving")}";
    private static readonly string s_processing = $"{s_nodes}/{s_test.WithRole("work-processing")}";
    private static readonly string s_sending = $"{s_nodes}/{s_test.WithRole("sending")}";

    private static Published Cluster()
    {
        return new Published(
            new($"{s_receiving}/ReceiveLocation/tcp", HealthState.Fine, 0, "", s_now),
            new($"{s_processing}/ReceiveLocation/tcp", HealthState.Fine, 0, "", s_now),
            new($"{s_sending}/ReceiveLocation/file", HealthState.Stressed, 55, "slow", s_now));
    }

    [Fact]
    public void AScopeWithNothingAtItDoesNotExist()
    {
        IOperatorSurface surface = Cluster();
        string absent = $"{s_receiving}-absent";

        Assert.True(surface.Describe(s_receiving).Exists);
        Assert.False(surface.Describe(absent).Exists);
        Assert.Empty(ScopeItem.Selected(surface, ScopeSelection.Exactly(absent)));
    }

    [Fact]
    public void AWildcardsRowsComeWorstFirst()
    {
        IOperatorSurface surface = Cluster();
        ScopeSelection chosen = ScopeSelection.Of(surface, $"{s_nodes}/*", out _)!;

        IReadOnlyList<ScopeItem> rows = ScopeItem.Selected(surface, chosen);

        // The worst first, then the equals by scope.
        Assert.Equal(
            [s_sending, .. new[] { s_receiving, s_processing }.Order(StringComparer.Ordinal)],
            rows.Select(row => row.Scope));
    }

    /// <summary>A node's own row says what the node is for, from the roles it
    /// published (the owner, 2026-11-12: <i>what are nodes purpose</i>), read
    /// and listed alike; a row beneath it, the cluster's, and a node's that
    /// declared nothing a surface can read say nothing.</summary>
    [Fact]
    public void ANodesRowSaysItsPurposeAndNoOtherRowDoes()
    {
        IOperatorSurface surface = new Published(
            new(
                $"{s_receiving}/capability", HealthState.Fine, 0,
                "declares receiving; Node capabilities online; x", s_now),
            new($"{s_receiving}/ReceiveLocation/tcp", HealthState.Fine, 0, "", s_now),
            new($"{s_processing}/ReceiveLocation/tcp", HealthState.Fine, 0, "", s_now));

        string purpose = surface.Describe(s_receiving).Purpose;

        Assert.Equal(English.Purpose("receiving"), purpose);
        Assert.StartsWith("receiving: ", purpose, StringComparison.Ordinal);
        Assert.Equal(
            purpose, surface.Children(s_nodes).Single(row => row.Scope == s_receiving).Purpose);
        Assert.Empty(surface.Describe(s_processing).Purpose);
        Assert.Empty(surface.Describe($"{s_receiving}/ReceiveLocation").Purpose);
        Assert.Empty(surface.Describe(s_test.Scope).Purpose);
    }

    [Fact]
    public void ARowWithNoHealthSaysSoInWords()
    {
        Assert.Equal("nothing recorded", English.Mood(null));
        Assert.Equal(English.Mood(HealthState.Fine), English.Mood((HealthState?)HealthState.Fine));
    }

    /// <summary>A surface over records a test wrote, answering as every real
    /// surface answers: the leaves beneath a scope.</summary>
    private sealed class Published(params HealthRecord[] records) : IOperatorSurface
    {
        public string Source => "PUBLISHED — a test wrote these";

        public IReadOnlyList<HealthRecord> Health(string scope)
        {
            return ScopeTree.WorstFirst(
                records.Where(record => ScopeTree.Beneath(record.Scope, scope)));
        }

        public MeasurementRecord? Measure(string scope, Counted counted)
        {
            return null;
        }

        public string PauseScope(string scope, string who, HeldCaller? caller)
        {
            return "no";
        }

        public string ResumeScope(string scope, HeldCaller? caller)
        {
            return "no";
        }
    }
}
