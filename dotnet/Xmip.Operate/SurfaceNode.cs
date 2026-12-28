using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json.Serialization.Metadata;
using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>What a surface read, where it was another than the one asked
/// after: which reading it is, its revision, where a drill starts, who
/// published in its own words, and — where it changed — the publication as
/// section 8 lends one and its scope tree as section 28.1 holds one, each the
/// caller's to free; zero otherwise.</summary>
public sealed record SurfaceReading(
    ulong Reading, bool Changed, ulong Revision, string Root, string Said,
    nint Publication, nint Index);

/// <summary>
/// One surface the runtime opened (section 28.2): read, followed, asked to
/// act. Any thread may call it at once; disposing it releases the surface
/// and ends its follow once every call in flight has returned
/// (<see cref="SurfaceHandle"/>). One nobody disposed is released when its
/// handle is collected. What it asks of a node, <c>SurfaceNode.Asked.cs</c>.
/// </summary>
public sealed partial class SurfaceNode : IDisposable
{
    // An answer fits this first: asked again at its length where asking
    // twice changes nothing, an act's read in this room once.
    private const int Answered = 64 * 1024;

    // Where a drill starts when the reading says none.
    private const string Root = "xmip:///";

    private readonly SurfaceHandle _handle;

    private bool _disposed;

    internal SurfaceNode(SurfaceHandle handle)
    {
        _handle = handle;
    }

    /// <summary>Whether it was released: nothing it is asked crosses then.</summary>
    public bool Disposed => Volatile.Read(ref _disposed);

    /// <summary>Where its answers come from, in words.</summary>
    public string Source()
    {
        if (!Enter())
        {
            return "disposed";
        }

        try
        {
            return Text(RuntimeExports.SurfaceSource, 0, string.Empty).Text;
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>How it stands, nothing asked of a node
    /// (<see cref="SurfaceStanding"/>).</summary>
    public SurfaceStanding Standing()
    {
        StandingWire said = Taken(
            RuntimeExports.SurfaceStanding,
            0,
            string.Empty,
            again: true,
            OperateJson.Default.StandingWire);

        return new SurfaceStanding(
            said.Connected,
            OperateJson.Text(said.Reason),
            said.Gathers,
            OperateJson.Text(said.Declines));
    }

    /// <summary>The publication it answers from now as TOML, as its publisher
    /// writes it, asked only here and never on a tick; empty where nothing
    /// was published or it was released.</summary>
    public string Published()
    {
        if (!Enter())
        {
            return string.Empty;
        }

        try
        {
            (XmipStatus status, string text) =
                Text(RuntimeExports.SurfacePublished, 0, string.Empty);
            return status == XmipStatus.Ok ? text : string.Empty;
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Whether it answers now: a node that answers, a snapshot whose
    /// file is there.</summary>
    public bool Answers()
    {
        if (!Enter())
        {
            return false;
        }

        try
        {
            Check(RuntimeExports.SurfaceAnswers(_handle, out byte answers));
            return answers != 0;
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>What it answers from now; the publication and its tree handed
    /// only where the reading is another than <paramref name="seen"/>.</summary>
    public SurfaceReading Read(ulong seen)
    {
        if (!Enter())
        {
            return Unread(seen);
        }

        try
        {
            nint publication = 0;
            nint index = 0;
            Reading reading = new()
            {
                Surface = _handle,
                Seen = seen,
                Publication = new Span<nint>(ref publication),
                Index = new Span<nint>(ref index),
            };

            // Asked first with no room: an unchanged reading answers nothing
            // and costs no allocation; a changed one says how much room its
            // head needs.
            return NativeAnswer.Ask<Reading, SurfaceReading>(
                reading,
                0,
                static (asked, into, out length) => RuntimeExports.SurfaceRead(
                    asked.Surface,
                    asked.Seen,
                    out asked.Publication[0],
                    out asked.Index[0],
                    into,
                    (nuint)into.Length,
                    out length),
                static (asked, status, head) =>
                {
                    Check(status);

                    if (head.IsEmpty)
                    {
                        return Unread(asked.Seen);
                    }

                    SurfaceHeadWire said = OperateJson.Read(
                        head, OperateJson.Default.SurfaceHeadWire);

                    return new SurfaceReading(
                        said.Reading,
                        said.Changed,
                        said.Revision,
                        said.Root ?? Root,
                        OperateJson.Text(said.Said),
                        asked.Publication[0],
                        asked.Index[0]);
                });
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Wait until its follow has told more than <paramref name="seen"/>
    /// times, <see cref="Wake"/> ends the wait, or <paramref name="within"/>
    /// passed: how many times and the revision it last told. The first wait
    /// starts the follow, which tells once at once.</summary>
    public (ulong Told, ulong Revision) Wait(ulong seen, TimeSpan within)
    {
        if (!Enter())
        {
            return (seen, 0);
        }

        try
        {
            Check(RuntimeExports.SurfaceWait(
                _handle,
                seen,
                (uint)Math.Clamp(within.TotalMilliseconds, 0, uint.MaxValue),
                out ulong told,
                out ulong revision));
            return (told, revision);
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>End one wait on its follow with nothing told: the one under
    /// way, or the next where none is.</summary>
    public void Wake()
    {
        if (!Enter())
        {
            return;
        }

        try
        {
            Check(RuntimeExports.SurfaceWake(_handle));
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Release the surface once every call in flight returned, a
    /// wait on its follow ended for it.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        // A wait entered before the surface was disposed holds the handle.
        _ = RuntimeExports.SurfaceWake(_handle);
        _handle.Dispose();
    }

    // What an unchanged reading, or a disposed surface, answers.
    private static SurfaceReading Unread(ulong seen)
    {
        return new SurfaceReading(seen, false, 0, Root, string.Empty, 0, 0);
    }

    // One asking, the answer as text whatever the status: asked again at its
    // length, as asking twice changes nothing.
    private (XmipStatus Status, string Text) Text(
        RuntimeExports.SurfaceAsk ask, ulong caller, string input)
    {
        return NativeAnswer.Ask(
            new Taking<string>(ask, _handle, caller, input, null),
            Answered,
            static (asked, into, out length) => asked.Ask(
                asked.Surface,
                asked.Caller,
                asked.Input,
                string.Empty,
                into,
                (nuint)into.Length,
                out length),
            static (_, status, said) => (status, Encoding.UTF8.GetString(said)));
    }

    // The runtime's answer read as JSON where it took the asking, a defect
    // where it refused: what is asked here is the surface's own.
    private T Taken<T>(
        RuntimeExports.SurfaceAsk ask, ulong caller, string input, bool again,
        JsonTypeInfo<T> type)
        where T : class
    {
        return TryTaken(ask, caller, input, again, type, out T? taken, out string? refusal, out _)
            ? taken
            : throw new InvalidOperationException(refusal);
    }

    // The runtime's answer read as JSON where it took the asking, true; false
    // with its words and its status where it refused: asked again at its length only where
    // `again` says asking twice changes nothing. Disposed, the caller's
    // defect.
    private bool TryTaken<T>(
        RuntimeExports.SurfaceAsk ask,
        ulong caller,
        string input,
        bool again,
        JsonTypeInfo<T> type,
        [NotNullWhen(true)] out T? taken,
        [NotNullWhen(false)] out string? refusal,
        out XmipStatus status,
        int room = Answered)
        where T : class
    {
        ObjectDisposedException.ThrowIf(!Enter(), this);

        try
        {
            Taking<T> taking = new(ask, _handle, caller, input, type);

            (status, taken, refusal) = again
                ? NativeAnswer.Ask<Taking<T>, (XmipStatus, T?, string?)>(
                    taking, Answered, Asking, Reading)
                : NativeOnce.Ask<Taking<T>, (XmipStatus, T?, string?)>(
                    taking, room, Asking, Reading);

            if (taken is null)
            {
                refusal ??= string.Empty;
                return false;
            }

            refusal = null;
            return true;
        }
        finally
        {
            Exit();
        }

        static XmipStatus Asking(Taking<T> asked, Span<byte> into, out nuint length) =>
            asked.Ask(
                asked.Surface,
                asked.Caller,
                asked.Input,
                string.Empty,
                into,
                (nuint)into.Length,
                out length);

        static (XmipStatus, T?, string?) Reading(
            Taking<T> asked, XmipStatus status, ReadOnlySpan<byte> said) =>
            status == XmipStatus.Ok && asked.Type is { } read
                ? (status, OperateJson.Read(said, read), null)
                : (status, null, Encoding.UTF8.GetString(said));
    }

    // The node's refusal, in its words.
    private static InvalidOperationException Refused(ReadOnlySpan<byte> said)
    {
        return new InvalidOperationException(Encoding.UTF8.GetString(said));
    }

    // A status that means a defect, the caller's or the runtime's: a surface
    // that reaches nothing answers OK and says why.
    private static void Check(XmipStatus status)
    {
        if (status != XmipStatus.Ok)
        {
            throw new InvalidOperationException(
                $"the runtime answered a surface with {status}");
        }
    }

    // A call crosses only while the surface is not disposed, the handle held
    // until it returns.
    private bool Enter()
    {
        return !Volatile.Read(ref _disposed) && HandleHold.Enter(_handle);
    }

    private void Exit()
    {
        HandleHold.Exit(_handle);
    }

    // What one asking is asked with, and the JSON its answer is read as.
    private readonly record struct Taking<T>(
        RuntimeExports.SurfaceAsk Ask,
        SurfaceHandle Surface,
        ulong Caller,
        string Input,
        JsonTypeInfo<T>? Type);

    // What a reading is asked with, and where the publication and its tree
    // are put.
    private readonly ref struct Reading
    {
        internal SurfaceHandle Surface { get; init; }
        internal ulong Seen { get; init; }
        internal Span<nint> Publication { get; init; }
        internal Span<nint> Index { get; init; }
    }
}
