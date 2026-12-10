using Xmip.Abi.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The pressure on what a node bounds, as every .NET surface reads it beside
/// the six figures (ADR-0076 clauses 1 and 5): rolled up beneath a scope as
/// its kind reads — threads summed, the longest wait, the least room —
/// carried on a row, said in one line in the runtime's words, and each
/// figure's and each mood's meaning the runtime's, observe's, never a copy.
/// </summary>
public sealed class PressureFiguresTest
{
    private static readonly TestCluster s_names = TestCluster.Read();
    private static readonly string s_node =
        $"{s_names.Scope}/node/{s_names.WithRole("sending")}";

    [Fact]
    public void ThePressureRollsUpAsItsKindReadsAndARowCarriesIt()
    {
        using TestFolder folder = new("pressure");
        string path = folder.Inside("pressure.xmip");
        File.WriteAllText(path, $$"""
            node = "{{s_names.Scope}}"
            [[records]]
            scope = "{{s_node}}/pressure/send-pool"
            state = "stressed"
            severity = 83
            evidence = "holds 40 of 48 threads"
            [[counts]]
            counted = "threads"
            value = 40
            scope = "{{s_node}}/pressure/send-pool"
            [[counts]]
            counted = "threads"
            value = 2
            scope = "{{s_node}}/pressure/work-pool"
            [[counts]]
            counted = "waited_ms"
            value = 900
            scope = "{{s_node}}/pressure/send-pool"
            [[counts]]
            counted = "waited_ms"
            value = 61000
            scope = "{{s_node}}/pressure/work-pool"
            [[counts]]
            counted = "room_bytes"
            value = 7000
            scope = "{{s_node}}/storage"
            """);
        using SnapshotOperator snapshot = new(path);
        IOperatorSurface surface = snapshot;

        PressureFigures pressure = surface.Pressure(s_node);

        Assert.Equal(42UL, pressure.Of(Counted.Threads));
        Assert.Equal(61_000UL, pressure.Of(Counted.WaitedMs));
        Assert.Equal(7_000UL, pressure.Of(Counted.RoomBytes));
        Assert.Null(pressure.Of(Counted.Waiting));
        Assert.Null(pressure.Of(Counted.Streams));
        Assert.Equal(
            [
                new PressureFigure(Counted.Threads, 42),
                new PressureFigure(Counted.WaitedMs, 61_000),
                new PressureFigure(Counted.RoomBytes, 7_000),
            ],
            pressure.Published);
        Assert.Equal("waited_ms", pressure.Published[1].Word);
        Assert.Equal("61,000", pressure.Published[1].Figure);
        Assert.Equal(English.Meaning(Counted.WaitedMs), pressure.Published[1].Meaning);
        Assert.Equal("threads 42  waited_ms 61,000  room_bytes 7,000", English.Pressure(pressure));
        Assert.False(surface.Figures(s_node).HasValues, "a level is no count");

        ScopeItem storage = surface.Describe($"{s_node}/storage");
        Assert.True(storage.Exists, "a scope with pressure alone is there");
        Assert.Equal(7_000UL, storage.Pressure.Of(Counted.RoomBytes));

        ScopeItem pool = ScopeItem.Children(surface, $"{s_node}/pressure")
            .Single(row => row.Name.EndsWith("send-pool", StringComparison.Ordinal));
        Assert.Equal(HealthState.Stressed, pool.Health);
        Assert.Equal("holds 40 of 48 threads", pool.Evidence);
        Assert.Equal(English.Meaning(HealthState.Stressed), pool.MoodMeaning);
        Assert.Equal(40UL, pool.Pressure.Of(Counted.Threads));
    }

    [Fact]
    public void NothingPublishedIsNoPressureAndSaysNothing()
    {
        PressureFigures none = PressureFigures.None("a");

        Assert.False(none.HasValues);
        Assert.Empty(none.Published);
        Assert.Equal(string.Empty, English.Pressure(none));
        Assert.Equal(none, PressureFigures.None("a"));
        Assert.Equal(10, PressureFigures.Kinds.Count);
    }

    [Fact]
    public void EachFigureMeansWhatTheRuntimeSays()
    {
        foreach (Counted counted in Enum.GetValues<Counted>())
        {
            Assert.Equal(RuntimeLibrary.Rules.Meaning(counted), English.Meaning(counted));
            Assert.NotEmpty(English.Meaning(counted));
        }

        Assert.Equal(string.Empty, English.Meaning((Counted)42));
    }

    [Fact]
    public void EachMoodMeansWhatTheRuntimeSays()
    {
        foreach (HealthState state in Enum.GetValues<HealthState>())
        {
            Assert.Equal(RuntimeLibrary.Rules.Meaning(state), English.Meaning(state));
            Assert.NotEmpty(English.Meaning(state));
        }

        Assert.Equal(string.Empty, English.Meaning(null));
        Assert.Equal(string.Empty, English.Meaning((HealthState)42));

        // A mood's tooltip: what it means, then its evidence, a line each.
        string done = English.Meaning(HealthState.Done);
        Assert.Equal($"{done}\nkey refused", English.MoodTooltip(HealthState.Done, "key refused"));
        Assert.Equal(done, English.MoodTooltip(HealthState.Done, null));
        Assert.Equal("key refused", English.MoodTooltip(null, "key refused"));
    }
}
