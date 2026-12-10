using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The snapshot surface over a small fixture: it reads what was published,
/// worst first, sums counts, declines to act, and says so when the file is
/// not there instead of pretending an empty estate (ADR-0052 clause 3).
/// </summary>
public sealed class SnapshotOperatorTest
{
    private static readonly string s_fixture =
        Path.Combine(AppContext.BaseDirectory, "Fixture", "snapshot.xmip");

    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The fixture's nodes, beneath the root, by what each declares.
    private static readonly string s_receiver = ScopeTree.Root + s_cluster.WithRole("receiving");
    private static readonly string s_sender = ScopeTree.Root + s_cluster.WithRole("sending");

    [Fact]
    public void ANewPublicationIsReadAndAnUnchangedOneIsNotParsedAgain()
    {
        using TestFolder folder = new("snapshot");
        string copy = folder.Inside("snapshot.xmip");
        File.Copy(s_fixture, copy);
        using SnapshotOperator surface = new(copy);

        IReadOnlyList<HealthRecord> first = surface.Health(ScopeTree.Root);
        IReadOnlyList<HealthRecord> again = surface.Health(ScopeTree.Root);
        Assert.Equal(first.Count, again.Count);

        File.WriteAllText(copy, $"node = \"{s_receiver}\"\n");
        File.SetLastWriteTimeUtc(copy, DateTime.UtcNow.AddSeconds(5));

        Assert.Empty(surface.Health(ScopeTree.Root));
    }

    [Fact]
    public void AReadThatCollidesWithThePublisherKeepsWhatWasReadLast()
    {
        // 2026-09-18: a file being replaced answers a reader with a sharing
        // violation or access denied. That is a moment, not an empty estate.
        // Windows's alone: elsewhere no open is refused for sharing (.NET's
        // FileShare.None is an advisory lock there, which no reader takes),
        // and the publisher renames a whole file over the last, so a reader
        // reads the last or the next whole; the runtime's own test holds
        // that on every system (operate::surface::snapshot, a publication
        // renamed over a file being read). Elsewhere it is said skipped, in
        // words, never passed.
        Assert.SkipUnless(
            OperatingSystem.IsWindows(),
            "a read refused for sharing is Windows's alone; the runtime's own test holds a "
                + "publication renamed over a file being read on every system");

        using TestFolder folder = new("snapshot");
        string copy = folder.Inside("snapshot.xmip");
        File.Copy(s_fixture, copy);
        using SnapshotOperator surface = new(copy);
        int before = surface.Health(ScopeTree.Root).Count;

        using (FileStream held = new(copy, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            held.SetLength(held.Length + 1);
            Assert.Equal(before, surface.Health(ScopeTree.Root).Count);
        }

        File.WriteAllText(copy, $"node = \"{s_receiver}\"\n");
        File.SetLastWriteTimeUtc(copy, DateTime.UtcNow.AddSeconds(5));
        Assert.Empty(surface.Health(ScopeTree.Root));
    }

    [Fact]
    public void ItsPublicationIsAnsweredAsItsPublisherWritesItAndNothingWhereNoneIs()
    {
        using TestFolder folder = new("snapshot");
        string again = folder.Inside("again.xmip");
        using SnapshotOperator surface = new(s_fixture);
        File.WriteAllText(again, surface.Published());
        using SnapshotOperator written = new(again);

        Assert.Equal(
            surface.Health(ScopeTree.Root).Select(record => record.ToString()),
            written.Health(ScopeTree.Root).Select(record => record.ToString()));
        Assert.NotEmpty(written.Health(ScopeTree.Root));

        using SnapshotOperator none = new(folder.Inside("none.xmip"));
        Assert.Empty(none.Published());
    }

    [Fact]
    public void ReadsEveryRecordWorstFirst()
    {
        using SnapshotOperator surface = new(s_fixture);

        IReadOnlyList<HealthRecord> all = surface.Health(ScopeTree.Root);

        Assert.Equal(5, all.Count);
        Assert.Equal($"{s_receiver}/ReceiveLocation/party", all[0].Scope);
        Assert.Equal(HealthState.Done, all[0].State);
        Assert.Equal(95, all[0].Severity);
        Assert.Equal("connection refused by party-x (192.0.2.21:22)", all[0].Evidence);
        Assert.Equal(HealthState.Stressed, all[1].State);
        Assert.Equal(HealthState.Paused, all[2].State);
        Assert.Equal(HealthState.Fine, all[3].State);
    }

    [Fact]
    public void TheRootIsWhereThePublisherSaysItPublishesWhereAnythingIsBeneathIt()
    {
        // This fixture names the work processing node and publishes beneath the
        // receiving and the sending one: a drill that started at the
        // work processing node would start on nothing.
        using TestFolder folder = new("no-such-snapshot");
        using SnapshotOperator node = new(s_fixture);
        using SnapshotOperator cluster =
            new(Path.Combine(AppContext.BaseDirectory, "Fixture", "cluster.xmip"));
        using SnapshotOperator none = new(folder.Inside("no-such-snapshot.xmip"));
        Assert.Equal(ScopeTree.Root, node.Root());
        Assert.Equal(s_cluster.Scope, cluster.Root());
        Assert.Equal(ScopeTree.Root, none.Root());
    }

    [Fact]
    public void PausedIsAMoodNotAnEvidenceString()
    {
        using SnapshotOperator surface = new(s_fixture);

        HealthRecord warehouse = surface.Health($"{s_sender}/SendPort/warehouse").Single();

        Assert.Equal(HealthState.Paused, warehouse.State);
    }

    [Fact]
    public void ObservedIsReadFromUnixNanos()
    {
        using SnapshotOperator surface = new(s_fixture);

        HealthRecord party = surface.Health($"{s_receiver}/ReceiveLocation/party").Single();

        Assert.Equal(
            DateTimeOffset.UnixEpoch.AddTicks(1789111684000000000 / 100), party.Observed);
    }

    [Fact]
    public void HealthBeneathAScopeIsOnlyWhatIsBeneathIt()
    {
        using SnapshotOperator surface = new(s_fixture);

        IReadOnlyList<HealthRecord> sending = surface.Health(s_sender);

        Assert.Equal(2, sending.Count);
        Assert.All(sending, record => Assert.Equal(
            ScopeTree.Parts(s_sender)[0], ScopeTree.Parts(record.Scope)[0]));
    }

    [Fact]
    public void CountsAreSummedAtTheNodeTheSnapshotNames()
    {
        using SnapshotOperator surface = new(s_fixture);

        Assert.Equal(1_284UL, surface.Measure(ScopeTree.Root, Counted.Streams)!.Value);
        Assert.Equal(2_110UL, surface.Measure(ScopeTree.Root, Counted.Journeys)!.Value);
        Assert.Null(surface.Measure(ScopeTree.Root, Counted.Messages));
        Assert.Null(surface.Measure(s_receiver, Counted.Streams));
        Assert.Equal(2UL, surface.Measure(ScopeTree.Root, Counted.Retrying)!.Value);
        Assert.Equal(1UL, surface.Measure(ScopeTree.Root, Counted.Failed)!.Value);
    }

    [Fact]
    public void TheSourceNamesTheFile()
    {
        using SnapshotOperator surface = new(s_fixture);

        Assert.True(surface.Exists);
        Assert.Equal($"SNAPSHOT — {s_fixture}", surface.Source);
    }

    [Fact]
    public void AMissingFileIsSaidSoAndReportsNothing()
    {
        using TestFolder folder = new("no-such-snapshot");
        string missing = folder.Inside("no-such-snapshot.xmip");
        using SnapshotOperator surface = new(missing);

        Assert.False(surface.Exists);
        Assert.Equal($"SNAPSHOT — no file at {missing}", surface.Source);
        Assert.Empty(surface.Health(ScopeTree.Root));
        Assert.Null(surface.Measure(ScopeTree.Root, Counted.Streams));
    }

    [Fact]
    public void AFileThatAppearsLaterIsReadOnTheNextQuery()
    {
        using TestFolder folder = new("late-snapshot");
        string later = folder.Inside("late-snapshot.xmip");
        using SnapshotOperator surface = new(later);

        Assert.Empty(surface.Health(ScopeTree.Root));

        File.Copy(s_fixture, later);

        Assert.Equal(5, surface.Health(ScopeTree.Root).Count);
    }

    [Fact]
    public void ARecordOfWhatWasPublishedCannotBePausedOrResumed()
    {
        using SnapshotOperator surface = new(s_fixture);

        string paused = surface.PauseScope(ScopeTree.Root, "alice", caller: null);
        string resumed = surface.ResumeScope(ScopeTree.Root, caller: null);

        Assert.Contains("cannot be paused", paused, StringComparison.Ordinal);
        Assert.Contains("cannot be resumed", resumed, StringComparison.Ordinal);
        Assert.Equal(5, surface.Health(ScopeTree.Root).Count);

        // A refusal says so in its outcome, which every surface reads
        // (ADR-0014, amendment 2026-12-09).
        ScopeOperation control = surface.Control(
            ScopeTree.Root, ScopeAction.Pause, "alice", caller: null);
        Assert.False(control.Applied);
        Assert.Equal(Acted.Refused, control.Outcome);
    }

    [Fact]
    public void ASnapshotSaysItDeclinesEveryActBeforeOneIsAsked()
    {
        // The capability a surface reads to offer no act it would only
        // decline (ADR-0052, amendment 2026-12-09): the runtime's standing,
        // never the surface's kind or name — through the gate as well.
        using TestFolder folder = new("snapshot-declines");
        using SnapshotOperator surface = new(s_fixture);
        using RoleContext operating = new(Role.Operator, RoleAssignment.ProcessCaller());
        GatedOperator gated = new(
            surface, operating, new ProgramAudit("Xmip.Surface.Test", folder.Inside("audit")));

        Assert.Equal(SnapshotOperator.NotActed, surface.Declines);
        Assert.Equal(SnapshotOperator.NotActed, gated.Declines);
        Assert.False(string.IsNullOrEmpty(surface.Declines));

        // Read here, from a file on this machine: nowhere else.
        Assert.Equal(string.Empty, gated.Elsewhere);
    }
}
