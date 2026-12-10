using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// One surface the runtime opened (section 28.2), as every .NET operator
/// over it holds it: its reading kept until the runtime says another is
/// there, and its one follow told to every watch. What a reading is, when a
/// publication is read again and what a follow tells are the runtime's
/// (<c>operate::surface</c>); this keeps what .NET holds and waits.
/// </summary>
/// <param name="node">The surface the runtime opened.</param>
/// <param name="readsAhead">Whether a telling is read before a watch is
/// told of it, and nothing asked of the runtime between tellings while one
/// follows: a snapshot's, whose follow reads each publication once as it
/// changes so that no view does (ADR-0052, amendment 2026-09-15). A node's
/// listener is told first and read by the first question after it, as the
/// runtime's follow says: until 2026-10-13 a .NET watch heard of a change
/// 1.7 ms after the node posted it.</param>
/// <param name="clock">What a change's time is read from.</param>
internal sealed class HeldSurface(SurfaceNode node, bool readsAhead, TimeProvider clock)
    : IDisposable
{
    // How long one wait on the runtime's follow lasts before the follower
    // looks whether any watch is left.
    private static readonly TimeSpan s_turn = TimeSpan.FromMilliseconds(200);

    private readonly Lock _gate = new();
    private PublicationReading? _held;
    private ulong _reading = ulong.MaxValue;

    // How many tellings the watches heard, how many watches follow, and the
    // tellings heard when what is held was read.
    private long _told;
    private int _watching;
    private long _readAt = -1;

    // Whether every question is answered from what was read, read again only
    // where a follow told of another reading since (Hold).
    private volatile bool _holding;

    // The watches, each told through a queue of its own that keeps the
    // latest change; the one thread that waits on the runtime's follow for
    // them while any is told, and the tellings it heard; and the follow's
    // first telling, which every snapshot watch begins at.
    private readonly Lock _watchGate = new();
    private readonly List<Channel<SurfaceChange>> _watches = [];
    private readonly TaskCompletionSource _begun =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Thread? _follower;
    private ulong _heard;

    public SurfaceNode Node { get; } = node;

    public string Source => Node.Source();

    /// <summary>
    /// Answer every question from what was read, asking the runtime again
    /// only where a follow told of another reading since: a surface opened
    /// for one answer, as a cmdlet's is. A node's listener nothing follows is
    /// otherwise read on every question, the whole publication fetched across
    /// its endpoint each time, and an answer that asks a question of each of
    /// its records fetched it once a record: <c>Get-XmipHealth -Local</c>
    /// took 3 to 7 seconds for 264 records where <c>xmip health</c>, which
    /// reads once, took 0.3 (2026-12-08). What could not be read is never
    /// held: the next question asks again.
    /// </summary>
    public void Hold()
    {
        _holding = true;
    }

    /// <summary>Why the runtime's surface declines every act, empty where an
    /// act is asked at a node's door (<see cref="SurfaceStanding"/>).</summary>
    public string Declines => Node.Standing().Declines;

    /// <summary>What the surface answers from now, read again only where the
    /// runtime says another reading is there.</summary>
    public PublicationReading Read()
    {
        if ((_holding || (readsAhead && Volatile.Read(ref _watching) > 0))
            && Volatile.Read(ref _readAt) == Volatile.Read(ref _told)
            && Volatile.Read(ref _held) is { } followed)
        {
            return followed;
        }

        lock (_gate)
        {
            long heard = Volatile.Read(ref _told);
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

    /// <summary>The change the surface is at now, then one each time its
    /// follow tells, until <paramref name="stop"/>.</summary>
    public async IAsyncEnumerable<SurfaceChange> WatchAsync(
        [EnumeratorCancellation] CancellationToken stop = default)
    {
        Channel<SurfaceChange> changes = Channel.CreateBounded<SurfaceChange>(
            new BoundedChannelOptions(1)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = true,
            });
        Watch(changes);

        // A stop ends the watch by completing its queue, so the wait below
        // answers false rather than throwing: the normal end of a watch.
        using CancellationTokenRegistration stopped = stop.Register(
            static queue => (queue as ChannelWriter<SurfaceChange>)?.TryComplete(),
            changes.Writer);

        try
        {
            // A snapshot's follow is started, and its first telling waited
            // for and read, before the change it is at is said, on the
            // caller's own step: the runtime watches the file's folder and
            // tells at once, so the change it is at comes as every watch's
            // first, before a view renders over it, and what is told after
            // is a change. Said on another thread, it came after the view
            // had rendered and re-rendered it beneath the operator
            // (ClusterTopologyTest, 2026-11-17), so the wait holds the
            // caller's thread, which the follow never needs: it has its own.
            // A node's follow may wait on its node to answer, so its change
            // is said first. A stop before the telling ends the watch with
            // nothing said.
            if (readsAhead && !Begun(stop))
            {
                yield break;
            }

            yield return SurfaceChange.Initial(Source, clock);

            while (!stop.IsCancellationRequested
                && await changes.Reader.WaitToReadAsync(CancellationToken.None)
                    .ConfigureAwait(false))
            {
                while (!stop.IsCancellationRequested
                    && changes.Reader.TryRead(out SurfaceChange? change))
                {
                    yield return change;
                }
            }
        }
        finally
        {
            Unwatch(changes);
        }
    }

    /// <summary>The action <paramref name="action"/> on
    /// <paramref name="objects"/>, as <paramref name="caller"/>, each node
    /// asked once with every object of its own: what came of each, in their
    /// order (ADR-0052, amendment 2026-12-09). Where the surface refuses
    /// the call whole — no action Xmip declares, input that does not read —
    /// every object is refused in its words: said, not thrown, one per
    /// object as ever.</summary>
    public IReadOnlyList<ObjectActed> Act(
        HeldCaller? caller, uint action, IReadOnlyList<IActionable> objects)
    {
        ArgumentNullException.ThrowIfNull(objects);

        (ObjectType Type, ActionDeclared Action)? declared =
            RuntimeLibrary.Rules.Actions.Declared(action);
        string type = declared?.Type.Name ?? string.Empty;
        string name = declared?.Action.Name ?? string.Empty;

        if (!Node.TryAct(
            caller,
            action,
            objects,
            out IReadOnlyList<(string Node, string Target, int Outcome, string Said)>? acted,
            out string? refusal))
        {
            string said = refusal;
            return [.. objects.Select(one => new ObjectActed(
                one.Node, one.Target, type, name, Acted.Refused, said))];
        }

        return [.. acted.Select(one => new ObjectActed(
            one.Node, one.Target, type, name, Outcome(one.Outcome), one.Said))];
    }

    /// <summary>Pause or resume <paramref name="scope"/>, asked as
    /// <paramref name="caller"/> at the door of the node it is on: taken,
    /// asked or refused (ADR-0014, amendment 2026-12-09).</summary>
    public ScopeOperation Control(
        HeldCaller? caller, string scope, ScopeAction action, string who)
    {
        (bool applied, int outcome, string result) = Node.Control(
            caller, scope, action == ScopeAction.Pause ? "pause" : "resume", who);
        Acted came = Outcome(outcome);
        return new ScopeOperation(scope, action, applied, result)
        {
            Outcome = came,
        };
    }

    /// <summary>The Messages that failed at or beneath <paramref name="scope"/>,
    /// each Port's page from <paramref name="from"/>, at most
    /// <paramref name="most"/>.</summary>
    public FailedMessageList Failed(string scope, ulong from, uint most)
    {
        // The runtime's answer reaches .NET as text (SurfaceNode.Failed) and
        // its reader takes UTF-8: encoded into a rented buffer, read whole,
        // and the buffer given back, never a new array per list.
        string answer = Node.Failed(scope, from, most);
        byte[] rented = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetByteCount(answer));

        try
        {
            int written = Encoding.UTF8.GetBytes(answer, rented);
            return FailedMessageList.Parse(rented.AsMemory(0, written));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    public void Dispose()
    {
        Node.Dispose();
    }

    // A watch told from now, and the follower started where none waits.
    private void Watch(Channel<SurfaceChange> changes)
    {
        lock (_watchGate)
        {
            _watches.Add(changes);
            Interlocked.Increment(ref _watching);

            if (_follower is null)
            {
                _follower = new Thread(Follow)
                {
                    IsBackground = true,
                    Name = "xmip-surface-watch",
                };
                _follower.Start();
            }
        }
    }

    private void Unwatch(Channel<SurfaceChange> changes)
    {
        lock (_watchGate)
        {
            _ = _watches.Remove(changes);
            Interlocked.Decrement(ref _watching);
        }
    }

    // The follow's first telling — it tells once at once, after the reading
    // it starts from — waited for, then the reading as it is now, read and
    // asked ahead: where a snapshot's watch begins. False where the stop
    // came first: whichever of the two handles is set ends the wait, and
    // neither throws.
    private bool Begun(CancellationToken stop)
    {
        _ = WaitHandle.WaitAny(
            [((IAsyncResult)_begun.Task).AsyncWaitHandle, stop.WaitHandle]);

        if (stop.IsCancellationRequested)
        {
            return false;
        }

        Interlocked.Increment(ref _told);
        Read().AskAhead();
        return true;
    }

    // The one wait on the runtime's follow, on a thread of its own while any
    // watch is told, so no watch holds a thread of the pool between
    // tellings: each telling read, and what every view asks of it asked,
    // where this reads ahead, then told to every watch at once. The follow's
    // first telling is the change each watch begins at, never told as one.
    // A surface released, or a wait the runtime fails, ends every watch.
    private void Follow()
    {
        try
        {
            while (true)
            {
                ulong from = _heard;
                (ulong tells, ulong revision) = Node.Wait(from, s_turn);

                if (Node.Disposed)
                {
                    End(null);
                    return;
                }

                if (tells > from)
                {
                    _heard = from == 0 ? 1 : tells;

                    // Every telling counted, so what a held surface answers
                    // from is read again after it (Hold).
                    Interlocked.Increment(ref _told);

                    if (readsAhead)
                    {
                        Read().AskAhead();
                    }

                    if (from == 0)
                    {
                        _ = _begun.TrySetResult();
                    }
                    else
                    {
                        Tell(new SurfaceChange(
                            revision, SurfaceChangeKind.All, clock.GetUtcNow(), Source));
                    }
                }

                lock (_watchGate)
                {
                    if (_watches.Count == 0)
                    {
                        _follower = null;
                        return;
                    }
                }
            }
        }
        catch (Exception failed) when (failed is not OutOfMemoryException)
        {
            End(failed);
        }
    }

    private void Tell(SurfaceChange change)
    {
        lock (_watchGate)
        {
            foreach (Channel<SurfaceChange> watch in _watches)
            {
                _ = watch.Writer.TryWrite(change);
            }
        }
    }

    // Every watch ended, with what failed where the wait failed.
    private void End(Exception? failed)
    {
        lock (_watchGate)
        {
            foreach (Channel<SurfaceChange> watch in _watches)
            {
                _ = watch.Writer.TryComplete(failed);
            }

            _follower = null;
        }

        _ = _begun.TrySetResult();
    }

    // XMIP_ACTED_*, as section 28.3 numbers what came of an act; any number
    // the header does not name is refused.
    private static Acted Outcome(int outcome)
    {
        return outcome switch
        {
            (int)Acted.Taken => Acted.Taken,
            (int)Acted.Asked => Acted.Asked,
            _ => Acted.Refused,
        };
    }
}
