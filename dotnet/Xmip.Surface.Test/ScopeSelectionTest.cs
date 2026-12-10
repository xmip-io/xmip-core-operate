using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// A scope argument that selects among scopes that exist takes a wildcard
/// (ADR-0059 clause 7, read for every surface), matched by the one
/// <see cref="ScopePattern"/>. What an argument selects is decided here once
/// for <c>xmip</c> and the cmdlets alike, and a pattern that names nothing
/// is REFUSED — success with silence would read as all clear. Held in
/// <c>Xmip.Cli.Test</c> until 2026-09-24, when the rule moved here.
/// </summary>
public sealed class ScopeSelectionTest
{
    private static readonly DateTimeOffset s_now = new(2026, 9, 11, 12, 0, 0, TimeSpan.Zero);

    private static readonly TestCluster s_test = TestCluster.Read();

    // The test cluster's nodes by what each declares, and a sibling whose
    // name the receiving node's is a prefix of.
    private static readonly string s_receiver = s_test.WithRole("receiving");
    private static readonly string s_longer = $"{s_receiver}2";
    private static readonly string s_processor = s_test.WithRole("work-processing");
    private static readonly string s_sender = s_test.WithRole("sending");
    private static readonly string s_nodes = $"{s_test.Scope}/node";

    private static Published Cluster()
    {
        return new Published(
            new($"{s_nodes}/{s_receiver}/ReceiveLocation/tcp", HealthState.Fine, 0, "", s_now),
            new(
                $"{s_nodes}/{s_receiver}/ReceiveLocation/file",
                HealthState.Stressed,
                55,
                "slow",
                s_now),
            new($"{s_nodes}/{s_longer}/ReceiveLocation/tcp", HealthState.Fine, 0, "", s_now),
            new(
                $"{s_nodes}/{s_processor}/Subscription/json",
                HealthState.Done,
                90,
                "refused",
                s_now),
            new($"{s_nodes}/{s_sender}/SendPort/tcp", HealthState.Fine, 0, "", s_now));
    }

    [Fact]
    public void AnArgumentWithNoWildcardIsTheScopeItself()
    {
        ScopeSelection? chosen = ScopeSelection.Of(
            Cluster(), $"{s_nodes}/{s_receiver}", out string refusal);

        Assert.NotNull(chosen);
        Assert.False(chosen.Patterned);
        Assert.Equal([$"{s_nodes}/{s_receiver}"], chosen.Scopes);
        Assert.Equal(string.Empty, refusal);
        Assert.Equal(ScopeSelection.Exactly($"{s_nodes}/{s_receiver}").Scopes, chosen.Scopes);
    }

    [Fact]
    public void AnOmittedArgumentIsTheCluster()
    {
        ScopeSelection? chosen = ScopeSelection.Of(Cluster(), string.Empty, out _);

        Assert.NotNull(chosen);
        Assert.Equal([ScopeTree.Root], chosen.Scopes);
    }

    [Fact]
    public void AWildcardNamesTheTopmostScopesItMatches()
    {
        ScopeSelection? chosen = ScopeSelection.Of(Cluster(), $"{s_nodes}/{s_receiver}*", out _);

        Assert.NotNull(chosen);
        Assert.True(chosen.Patterned);

        // The two nodes themselves, not everything beneath them as well: a command
        // reads a scope and what is under it, so a child would be said twice.
        Assert.Equal([$"{s_nodes}/{s_receiver}", $"{s_nodes}/{s_longer}"], chosen.Scopes);
    }

    [Fact]
    public void APatternThatMatchesNothingIsRefusedNamingItAndWhatThereIs()
    {
        string nothing = $"{s_nodes}/{s_receiver}-absent*";
        ScopeSelection? chosen = ScopeSelection.Of(Cluster(), nothing, out string refusal);
        string[] there = [.. new[] { s_receiver, s_longer, s_processor, s_sender }.Order(
            StringComparer.Ordinal)];

        Assert.Null(chosen);
        Assert.StartsWith("REFUSED", refusal, StringComparison.Ordinal);
        Assert.Contains(nothing, refusal, StringComparison.Ordinal);
        Assert.Contains(
            $"beneath {s_nodes} there is: {string.Join(", ", there)}",
            refusal,
            StringComparison.Ordinal);
        Assert.Contains("source PUBLISHED", refusal, StringComparison.Ordinal);
    }

    /// <summary>A surface over records a test wrote, answering as every real
    /// surface answers: the leaves beneath a scope.</summary>
    private sealed class Published(params HealthRecord[] records) : IOperatorSurface
    {
        public string Source => "PUBLISHED — a test wrote these";

        public IReadOnlyList<HealthRecord> Health(string scope)
        {
            return [.. records.Where(record => ScopeTree.Beneath(record.Scope, scope))];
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
