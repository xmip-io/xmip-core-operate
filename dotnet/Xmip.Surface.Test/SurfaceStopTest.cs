using System.Diagnostics;

namespace Xmip.Surface.Test;

/// <summary>
/// The thread that waits on the runtime's follow ends as the last watch
/// leaves and as the surface is released, woken (<c>xmip_surface_wake_v1</c>):
/// the fastest of several within a millisecond. Until 2026-12-28 it looked
/// every 200 ms (open problem 342).
/// </summary>
[Collection(Measured.Name)]
public sealed class SurfaceStopTest
{
    private const int Stops = 10;

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(5);

    private static readonly string s_fixture =
        Path.Combine(AppContext.BaseDirectory, "Fixture", "snapshot.xmip");

    [Fact]
    public async Task TheLastWatchLeavingEndsTheFollowerAtOnce()
    {
        using HeldSurface surface = Held();
        TimeSpan fastest = TimeSpan.MaxValue;

        for (int stop = 0; stop < Stops; stop++)
        {
            (IAsyncEnumerator<SurfaceChange> watch, Thread follower) =
                await Watched(surface).ConfigureAwait(true);

            long began = Stopwatch.GetTimestamp();
            await watch.DisposeAsync().ConfigureAwait(true);
            Assert.True(follower.Join(s_patience));
            TimeSpan took = Stopwatch.GetElapsedTime(began);
            fastest = took < fastest ? took : fastest;
        }

        Assert.True(fastest < TimeSpan.FromMilliseconds(1), $"{fastest}");
    }

    [Fact]
    public async Task TheSurfaceReleasedEndsTheFollowerAndItsWatchesAtOnce()
    {
        TimeSpan fastest = TimeSpan.MaxValue;

        for (int stop = 0; stop < Stops; stop++)
        {
            HeldSurface surface = Held();
            (IAsyncEnumerator<SurfaceChange> watch, Thread follower) =
                await Watched(surface).ConfigureAwait(true);

            long began = Stopwatch.GetTimestamp();
            surface.Dispose();
            Assert.True(follower.Join(s_patience));
            TimeSpan took = Stopwatch.GetElapsedTime(began);
            fastest = took < fastest ? took : fastest;

            Assert.False(await watch.MoveNextAsync().ConfigureAwait(true));
            await watch.DisposeAsync().ConfigureAwait(true);
        }

        Assert.True(fastest < TimeSpan.FromMilliseconds(1), $"{fastest}");
    }

    private static HeldSurface Held()
    {
        return new HeldSurface(
            RuntimeLibrary.Rules.Surfaces.Snapshot(s_fixture),
            readsAhead: true,
            TimeProvider.System);
    }

    // A watch at its first change, and the thread that waits for the next.
    private static async Task<(IAsyncEnumerator<SurfaceChange> Watch, Thread Follower)> Watched(
        HeldSurface surface)
    {
        IAsyncEnumerator<SurfaceChange> watch =
            surface.WatchAsync(CancellationToken.None).GetAsyncEnumerator();
        Assert.True(await watch.MoveNextAsync().ConfigureAwait(true));
        Thread? follower = surface.Follower;
        Assert.NotNull(follower);
        return (watch, follower);
    }
}
