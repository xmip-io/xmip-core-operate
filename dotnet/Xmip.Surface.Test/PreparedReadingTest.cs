using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>Rendering keeps a complete model while the next native reading is prepared.</summary>
public sealed class PreparedReadingTest
{
    [Fact]
    public async Task ANoticeDoesNotMakeRenderingFetchTheNextPublication()
    {
        using ServedNode served = LocalOperatorTest.Serve(SnapshotReadCostTest.Publication(1));
        using LocalOperator node = new(served.Address);
        Assert.True(node.Connect(), node.Reason);
        IOperatorSurface surface = node;
        using CancellationTokenSource patience = new(TimeSpan.FromSeconds(30));
        await using IAsyncEnumerator<SurfaceChange> notices =
            node.WatchAsync(patience.Token).GetAsyncEnumerator(patience.Token);
        Assert.True(await notices.MoveNextAsync().ConfigureAwait(true));
        Assert.True(await notices.MoveNextAsync().ConfigureAwait(true));

        await using IAsyncEnumerator<SurfaceChange> readings =
            node.WatchReadingsAsync(patience.Token).GetAsyncEnumerator(patience.Token);
        Assert.True(await readings.MoveNextAsync().ConfigureAwait(true));
        Assert.Equal("round 1", surface.Run().Stress);

        served.Post(SnapshotReadCostTest.Publication(2));
        Assert.True(await notices.MoveNextAsync().ConfigureAwait(true));

        // The raw notice arrived, but the consumer has not asked for its
        // prepared reading yet. Rendering must still use the complete model
        // already adopted, rather than fetching revision 2 synchronously.
        Assert.Equal("round 1", surface.Run().Stress);
        Assert.True(await readings.MoveNextAsync().ConfigureAwait(true));
        Assert.Equal("round 2", surface.Run().Stress);

        await patience.CancelAsync().ConfigureAwait(true);
        Assert.False(await readings.MoveNextAsync().ConfigureAwait(true));
    }
}
