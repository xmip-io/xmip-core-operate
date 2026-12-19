using System.Runtime.CompilerServices;
using Xmip.Operate;

namespace Xmip.Surface;

// Rendering follows complete readings; raw change notices keep their low
// latency and do no speculative network work for consumers that need none.
internal sealed partial class HeldSurface
{
    private int _preparing;

    public PublicationReading Read()
    {
        return Volatile.Read(ref _preparing) > 0
            ? Volatile.Read(ref _held) ?? PublicationReading.Nothing(Source)
            : ReadCurrent();
    }

    public async IAsyncEnumerable<SurfaceChange> WatchReadingsAsync(
        [EnumeratorCancellation] CancellationToken stop = default)
    {
        Interlocked.Increment(ref _preparing);
        try
        {
            await foreach (SurfaceChange change in WatchAsync(stop).ConfigureAwait(false))
            {
                if (stop.IsCancellationRequested)
                {
                    yield break;
                }
                // The native ABI is synchronous. Adopt its immutable reading
                // off the renderer; every view shares the existing held model.
                _ = await Task.Run(ReadCurrent, CancellationToken.None).ConfigureAwait(false);
                if (stop.IsCancellationRequested)
                {
                    yield break;
                }
                yield return change;
            }
        }
        finally
        {
            Interlocked.Decrement(ref _preparing);
        }
    }

    /// <summary>What the surface answers from now, read again only where the
    /// runtime says another reading is there.</summary>
    private PublicationReading ReadCurrent()
    {
        if ((_holding || Volatile.Read(ref _preparing) > 0
                || (readsAhead && Volatile.Read(ref _watching) > 0))
            && Volatile.Read(ref _readAt) == Volatile.Read(ref _told)
            && Volatile.Read(ref _held) is { } followed)
        {
            return followed;
        }

        lock (_gate)
        {
            long heard = Volatile.Read(ref _told);
            if (Volatile.Read(ref _preparing) > 0 && _readAt == heard && _held is { } ready)
            {
                return ready;
            }
            SurfaceReading read = Node.Read(_reading);

            if (!read.Changed && _held is { } same)
            {
                Volatile.Write(ref _readAt, heard);
                return same;
            }

            if (read.Publication == 0 || read.Index == 0)
            {
                return _held ?? PublicationReading.Nothing(Source);
            }

            PublicationReading adopted = PublicationReading.Of(read, Source);
            _reading = read.Reading;
            Volatile.Write(ref _held, adopted);
            Volatile.Write(ref _readAt, heard);
            return adopted;
        }
    }

}
