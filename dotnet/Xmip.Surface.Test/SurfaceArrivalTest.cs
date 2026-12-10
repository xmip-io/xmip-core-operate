namespace Xmip.Surface.Test;

/// <summary>
/// A live view begun before its source recovers when the source arrives
/// (ADR-0052: events, not polling): a snapshot surface whose publication's
/// directory is not made yet says so at once and announces a change the
/// moment the file system notices the source made.
/// </summary>
public sealed class SurfaceArrivalTest : IDisposable
{
    private static readonly string s_fixture =
        Path.Combine(AppContext.BaseDirectory, "Fixture", "snapshot.xmip");

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    // Made, and the publication's directory two levels beneath it not.
    private readonly TestFolder _place = new("arrival");

    [Fact]
    public async Task ASnapshotWatchBegunBeforeItsDirectoryFollowsOnceItIsMade()
    {
        string directory = Path.Combine(_place.Path, "not", "made");
        string path = Path.Combine(directory, "snapshot.xmip");
        using SnapshotOperator surface = new(path);
        using CancellationTokenSource stop = new(s_patience);
        IAsyncEnumerator<SurfaceChange> follow =
            surface.WatchAsync(stop.Token).GetAsyncEnumerator(stop.Token);

        try
        {
            Assert.True(await follow.MoveNextAsync());
            Assert.Equal(0ul, follow.Current.Revision);
            Assert.Empty(surface.Health(ScopeTree.Root));

            ValueTask<bool> arrived = follow.MoveNextAsync();
            Directory.CreateDirectory(directory);
            File.Copy(s_fixture, path + ".next");
            File.Move(path + ".next", path);

            // The directory's arrival is a change, and the file's another
            // where it lands after the watch attached.
            Assert.True(await arrived);
            while (surface.Health(ScopeTree.Root).Count == 0)
            {
                Assert.True(await follow.MoveNextAsync());
            }

            // And it follows from there, as any watch does.
            ValueTask<bool> next = follow.MoveNextAsync();
            File.Copy(s_fixture, path + ".next");
            File.Move(path + ".next", path, overwrite: true);
            Assert.True(await next);
        }
        finally
        {
            await stop.CancelAsync();
            await follow.DisposeAsync();
        }
    }

    [Fact]
    public async Task AWatchStoppedBeforeItsFollowTellsSaysNothingAndThrowsNothing()
    {
        // The follow tells once at once, so whether a watch's first step
        // finds it told is the threads' race and is not asserted; a stop
        // before the step is not a race. The step comes back to this thread
        // done, where a blocking wait threw on the stop, and said the change
        // the surface is at where the follow had told first.
        using SnapshotOperator surface = new(s_fixture);
        using CancellationTokenSource stop = new();
        await stop.CancelAsync();
        IAsyncEnumerator<SurfaceChange> follow =
            surface.WatchAsync(stop.Token).GetAsyncEnumerator(stop.Token);

        try
        {
            ValueTask<bool> first = follow.MoveNextAsync();
            Assert.True(first.IsCompleted);
            Assert.False(await first);
        }
        finally
        {
            await follow.DisposeAsync();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _place.Dispose();
    }
}
