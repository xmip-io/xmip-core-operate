using System.Diagnostics;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// What an answer about a node on this machine costs, by the millisecond
/// rule (CONTRIBUTING: over a millisecond beyond load is a defect). A cmdlet
/// asks a question of each record it writes — <c>Get-XmipHealth</c> each
/// record's from and to and where it was read — and a node's surface that
/// nothing follows fetched the node's whole publication across its endpoint
/// for each: 3 to 7 seconds for 264 records on 2026-12-08, where
/// <c>xmip health</c>, which reads once, took 0.3. A held surface
/// (<see cref="ListenerOperator.Hold"/>) asks the node once: its first
/// question is the load, measured and reported, and each question after it
/// is answered from that reading in well under a millisecond of processor
/// time. The same question of a surface not held is printed beside it and
/// not asserted: it is a fetch of the publication across a pipe or socket,
/// the size of the cluster. A held surface that follows reads again at each
/// telling. Run alone (<see cref="Measured"/>), a cluster-sized publication
/// served by the runtime this estate built.
/// </summary>
[Collection(Measured.Name)]
public sealed class LocalAnswerCostTest(ITestOutputHelper output)
{
    // A record's question of a held surface, in processor time: a scope
    // looked up in what was read, and where it was read asked of the runtime.
    private const double Question = 0.1;

    [Fact]
    public void AHeldSurfaceAsksTheNodeOnceAndAnswersEachRecordFromThatReading()
    {
        using ServedNode served = LocalOperatorTest.Serve(SnapshotReadCostTest.Publication(1));
        using LocalOperator held = new(served.Address);
        held.Hold();
#pragma warning disable CA1859 // Asked as every view asks a surface, through its interface
        IOperatorSurface surface = held;
#pragma warning restore CA1859
        Assert.True(held.Connect(), held.Reason);

        Stopwatch first = Stopwatch.StartNew();
        IReadOnlyList<HealthRecord> records = surface.Health(ScopeTree.Root);
        first.Stop();
        Assert.Equal(SnapshotReadCostTest.Records, records.Count);
        output.WriteLine(
            $"the first question, the load: {first.Elapsed.TotalMilliseconds:F1} ms");

        double asked = Median(surface, records);
        output.WriteLine($"a record's question after it: {asked * 1000:F1} µs of processor time");
        Assert.True(asked < Question, $"a record's question of a held surface took {asked:F3} ms");

        using LocalOperator unheld = new(served.Address);
        IOperatorSurface fetching = unheld;
        Assert.True(unheld.Connect(), unheld.Reason);
        _ = fetching.Health(ScopeTree.Root);
        Stopwatch again = Stopwatch.StartNew();
        _ = fetching.FromTo(records[0].Scope);
        again.Stop();
        output.WriteLine(
            $"the same question of a surface not held, a fetch: "
            + $"{again.Elapsed.TotalMilliseconds:F1} ms");
    }

    [Fact]
    public async Task AHeldSurfaceThatFollowsReadsAgainAtEachTelling()
    {
        using ServedNode served = LocalOperatorTest.Serve(SnapshotReadCostTest.Publication(1));
        using LocalOperator held = new(served.Address);
        held.Hold();
        IOperatorSurface surface = held;
        Assert.True(held.Connect(), held.Reason);
        Assert.Equal("round 1", surface.Run().Stress);

        using CancellationTokenSource patience = new(TimeSpan.FromSeconds(30));
        await using IAsyncEnumerator<SurfaceChange> feed =
            surface.WatchAsync(patience.Token).GetAsyncEnumerator(patience.Token);

        // The change it is at, then the follow's telling of the reading it
        // starts from, as LocalOperatorTest waits for them.
        Assert.True(await feed.MoveNextAsync().ConfigureAwait(true));
        Assert.True(await feed.MoveNextAsync().ConfigureAwait(true));
        Assert.Equal("round 1", surface.Run().Stress);

        served.Post(SnapshotReadCostTest.Publication(2));
        Assert.True(await feed.MoveNextAsync().ConfigureAwait(true));
        Assert.Equal("round 2", surface.Run().Stress);
    }

    // The median of a record's question as Get-XmipHealth asks it of each:
    // its from and to, where it was read, and its records, over records
    // spread through the publication.
    private static double Median(IOperatorSurface surface, IReadOnlyList<HealthRecord> records)
    {
        double[] taken = new double[101];

        for (int at = 0; at < taken.Length; at++)
        {
            string scope = records[at * 97 % records.Count].Scope;
            long start = ProcessorTime.Thread();
            _ = surface.FromTo(scope);
            _ = surface.Source;
            _ = surface.Health(scope);
            taken[at] = ProcessorTime.Milliseconds(ProcessorTime.Thread() - start);
        }

        Array.Sort(taken);
        return taken[taken.Length / 2];
    }
}
