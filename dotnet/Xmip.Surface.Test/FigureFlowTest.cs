namespace Xmip.Surface.Test;

/// <summary>
/// What a scope is moving now, per second, between two publications (ADR-0052,
/// amendment 2026-09-20). One calculation, so the prompt and any other face
/// read one rate rather than each computing its own.
/// </summary>
public sealed class FigureFlowTest
{
    private static Figures At(ulong streams, ulong messages, ulong journeys)
    {
        return new Figures("xmip:///", streams, messages, journeys, null, null, null, null);
    }

    [Fact]
    public void TwoPublicationsAreARatePerSecondOverTheTimeBetweenThem()
    {
        FigureFlow flow = FigureFlow.Between(
            At(5_600, 700, 720), At(5_000, 640, 660), TimeSpan.FromSeconds(5));

        Assert.True(flow.Known);
        Assert.Equal(120, flow.Streams);
        Assert.Equal(12, flow.Messages);
        Assert.Equal(12, flow.Journeys);
    }

    [Fact]
    public void OnePublicationIsNoIntervalAndSoNoRate()
    {
        // Not known yet is not stalled, so it is null — which every surface
        // already shows as absent — and never zero.
        FigureFlow first = FigureFlow.Between(At(5_000, 640, 660), null, TimeSpan.Zero);

        Assert.False(first.Known);
        Assert.Null(first.Streams);
        Assert.Null(first.Messages);
        Assert.Null(first.Journeys);
        Assert.Equal(FigureFlow.Unknown, first);
    }

    [Fact]
    public void ZeroIsStalledAndIsSaidAsZero()
    {
        FigureFlow stalled = FigureFlow.Between(
            At(5_000, 640, 660), At(5_000, 640, 660), TimeSpan.FromSeconds(2));

        Assert.True(stalled.Known);
        Assert.Equal(0, stalled.Streams);
        Assert.Equal(0, stalled.Messages);
        Assert.Equal(0, stalled.Journeys);
    }

    [Fact]
    public void AFigureNeitherPublicationCarriesHasNoRate()
    {
        Figures now = new("xmip:///", 5_600, null, 720, null, null, null, null);
        Figures before = new("xmip:///", 5_000, null, 660, null, null, null, null);
        FigureFlow flow = FigureFlow.Between(now, before, TimeSpan.FromSeconds(10));

        Assert.Equal(60, flow.Streams);
        Assert.Null(flow.Messages);
        Assert.Equal(6, flow.Journeys);
    }

    [Fact]
    public void ACountThatFellIsAPublisherThatStartedOverAndNotAnInterval()
    {
        // A roll ends and another begins on the same path: the two figures
        // belong to two runs, and the difference between them is not work.
        FigureFlow flow = FigureFlow.Between(
            At(12, 3, 4), At(5_000, 640, 660), TimeSpan.FromSeconds(2));

        Assert.Null(flow.Streams);
        Assert.Null(flow.Messages);
        Assert.Null(flow.Journeys);
    }

    [Fact]
    public void ANegativeOrMissingIntervalIsUnknown()
    {
        Assert.Equal(
            FigureFlow.Unknown,
            FigureFlow.Between(At(1, 1, 1), At(0, 0, 0), TimeSpan.Zero));
        Assert.Equal(
            FigureFlow.Unknown,
            FigureFlow.Between(At(1, 1, 1), At(0, 0, 0), TimeSpan.FromSeconds(-3)));
    }

    [Fact]
    public void RetryBacklogHasNoRateAndFailedIsCumulative()
    {
        FigureFlow flow = FigureFlow.Between(
            Troubled(9, 3), Troubled(1, 1), TimeSpan.FromSeconds(4));

        Assert.Null(flow.Retrying);
        Assert.Equal(0.5, flow.Failed);
        Assert.True(flow.Known);
    }

    [Fact]
    public void ATroubleFigureNobodyPublishedHasNoRateEither()
    {
        FigureFlow flow = FigureFlow.Between(
            At(5_000, 640, 660), At(12, 3, 4), TimeSpan.FromSeconds(2));

        Assert.Null(flow.Retrying);
        Assert.Null(flow.Failed);
    }

    [Fact]
    public void AFigureAndItsRateAreAnsweredByTheKindCounted()
    {
        Figures now = Troubled(9, 3);
        FigureFlow flow = FigureFlow.Between(now, Troubled(1, 1), TimeSpan.FromSeconds(4));

        Assert.Equal(9UL, now.Of(Xmip.Abi.Operate.Counted.Retrying));
        Assert.Equal(1UL, now.Of(Xmip.Abi.Operate.Counted.Journeys));
        Assert.Null(now.Of(Xmip.Abi.Operate.Counted.Bytes));
        Assert.Null(flow.Of(Xmip.Abi.Operate.Counted.Retrying));
        Assert.Null(flow.Of(Xmip.Abi.Operate.Counted.Bytes));
    }

    [Fact]
    public void AWatchSaysNothingUntilItHasAnIntervalAndKeepsTheRateBefore()
    {
        FigureWatch watch = new();
        DateTimeOffset start = DateTimeOffset.UnixEpoch;

        Assert.Equal(FigureFlow.Unknown, watch.See(At(5_000, 640, 660), start, 1));

        FigureFlow first = watch.See(At(5_600, 700, 720), start.AddSeconds(5), 2);
        Assert.Equal(120, first.Streams);
        Assert.Null(watch.Before);

        // The same publication read again — a redraw — is no interval.
        Assert.Same(first, watch.See(At(5_600, 700, 720), start.AddSeconds(9), 2));

        FigureFlow stalled = watch.See(At(5_600, 700, 720), start.AddSeconds(7), 3);
        Assert.Equal(0, stalled.Streams);
        Assert.Same(first, watch.Before);
    }

    [Fact]
    public void AWatchWithNoFeedTakesEveryReadAsAPublication()
    {
        FigureWatch watch = new();
        DateTimeOffset start = DateTimeOffset.UnixEpoch;

        watch.See(At(10, 0, 0), start);

        Assert.Equal(5, watch.See(At(20, 0, 0), start.AddSeconds(2)).Streams);
    }

    [Fact]
    public void ReturningHistoryAndMaskedResetsAreNeverNewThroughput()
    {
        FigureWatch watch = new();
        static Figures Part(string id, ulong streams) =>
            At(streams, 0, 0) with { Scope = id };
        FigureFlow Read(int second, params Figures[] parts) =>
            watch.SeeGroup("receive", parts, DateTimeOffset.UnixEpoch.AddSeconds(second));

        Assert.Null(Read(0, Part("A", 100), Part("B", 1000)).Streams);
        Assert.Null(Read(1, Part("A", 110)).Streams);
        Assert.Null(Read(2, Part("A", 120), Part("B", 1020)).Streams);
        Assert.Equal(20, Read(3, Part("B", 1030), Part("A", 130)).Streams);
        Assert.Null(Read(4, Part("A", 2000), Part("B", 1)).Streams);
        Assert.Equal(2, Read(5, Part("A", 2001), Part("B", 2)).Streams);
        Assert.Null(Read(6, Part("A", 2002), Part("C", 1000)).Streams);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void WaitingIsAnInstantaneousCount(int pending)
    {
        Figures now = Troubled((ulong)pending, 0);
        FigureFlow flow = FigureFlow.Between(now, Troubled(10, 0), TimeSpan.FromSeconds(1));
        Assert.Equal((ulong)pending, now.Retrying);
        Assert.Null(flow.Of(Xmip.Abi.Operate.Counted.Retrying));
    }

    [Fact]
    public void RestartWithoutAGapInvalidatesOnlyAffectedCounters()
    {
        FigureWatch watch = new();
        DateTimeOffset start = DateTimeOffset.UnixEpoch;
        Figures receiver = Figures.None("A") with { PublisherStartedNs = 10, Streams = 50 };
        Figures sender = Figures.None("B") with
        {
            Retrying = 3,
            Failed = 10,
            PublisherStartedNs = 12,
            RetryAttempts = 20,
            RetrySuccesses = 4,
        };
        watch.SeeGroup("cluster", [receiver, sender], start);
        sender = sender with
        {
            PublisherStartedNs = 30,
            Failed = 100,
            RetryAttempts = 80,
            RetrySuccesses = 12,
        };
        FigureFlow restarted = watch.SeeGroup("cluster",
            [receiver with { Streams = 55 }, sender], start.AddSeconds(1));
        Assert.Equal(5, restarted.Streams);
        Assert.Null(restarted.Failed);
        Assert.Null(restarted.RetryAttempts);
        Assert.Null(restarted.RetrySuccesses);
        FigureFlow recovered = watch.SeeGroup("cluster",
            [receiver with { Streams = 60 }, sender with
            {
                Failed = 102, RetryAttempts = 86, RetrySuccesses = 16, Retrying = 3,
            }], start.AddSeconds(3));
        Assert.Equal(1, recovered.Failed);
        Assert.Equal(3, recovered.RetryAttempts);
        Assert.Equal(2, recovered.RetrySuccesses);
        Assert.Equal(3UL, watch.Current!.Retrying);
    }

    [Fact]
    public void FailureRatesKeepPublisherIdentityThroughTheRuntimeIndex()
    {
        const string First = "xmip:///Shop/node/A";
        const string Second = "xmip:///Shop/node/B";
        FigureWatch watch = new();
        FigureFlow Read(int tick, ulong generation, ulong failures, bool both)
        {
            DateTimeOffset now = DateTimeOffset.UnixEpoch.AddSeconds(tick);
            List<ScopeCount> counts =
            [
                new(First, Xmip.Abi.Operate.Counted.PublisherStartedNs, 1, now),
                new(First, Xmip.Abi.Operate.Counted.Failed, (ulong)tick, now),
            ];
            if (both)
            {
                counts.Add(new(Second, Xmip.Abi.Operate.Counted.PublisherStartedNs, generation, now));
                counts.Add(new(Second, Xmip.Abi.Operate.Counted.Failed, failures, now));
            }

            return watch.SeeScope(ScopeIndex.Build([], counts, (ulong)tick, "test"), ScopeTree.Root, now);
        }

        Assert.Null(Read(1, 2, 100, true).Failed);
        Assert.Null(Read(2, 2, 100, false).Failed);
        Assert.Null(Read(3, 2, 102, true).Failed);
        Assert.Equal(2, Read(4, 2, 103, true).Failed);
        Assert.Null(Read(5, 3, 300, true).Failed);
        Assert.Equal(2, Read(6, 3, 301, true).Failed);
    }

    [Fact]
    public void RetryBacklogAgeRequiresEveryPendingContributor()
    {
        Figures a = Troubled(2, 0) with { RetryOldestMs = 7_000 };
        Figures b = Troubled(1, 0) with { RetryOldestMs = 3_000 };
        Assert.Equal(7_000UL, Figures.Sum("all", [a, b]).RetryOldestMs);
        Assert.Null(Figures.Sum("all", [a, Troubled(1, 0)]).RetryOldestMs);
        Assert.Equal(7_000UL, Figures.Sum("all", [a, Troubled(0, 0)]).RetryOldestMs);
        Assert.Equal("7 s", English.RetryAge(7_000));
        Assert.Equal("30 retry attempts/min", English.Rate(Xmip.Abi.Operate.Counted.RetryAttempts, 0.5));
        Assert.Equal("1 successful retry/s", English.Rate(Xmip.Abi.Operate.Counted.RetrySuccesses, 1));
    }

    private static Figures Troubled(ulong retrying, ulong failed)
    {
        return new Figures("xmip:///", 1, 1, 1, null, retrying, failed, null);
    }
}
