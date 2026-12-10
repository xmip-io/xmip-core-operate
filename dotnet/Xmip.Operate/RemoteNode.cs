using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>What a remote node's follow has told: how many times, the
/// revision of the publication it follows, whether it is reached, which
/// publication it follows — <see cref="RemoteFollows.Answered"/> while the
/// node's answer has not decided, and while it is lost — and, where it is not
/// reached, why.</summary>
public sealed record RemoteFollow(
    ulong Told, ulong Revision, bool Reachable, RemoteFollows Follows, string Reason);

/// <summary>
/// A node reached at its operate address (section 17), held open until
/// disposed. Any thread may call it at once: a follow's wait on one, a
/// read or an act on another. Disposing ends the follow, wakes every wait,
/// and frees the handle once every call in flight has returned
/// (<see cref="RemoteHandle"/>), so nothing crosses after it is freed. Its
/// secrets' calls are in RemoteNode.Secrets.cs.
/// </summary>
public sealed partial class RemoteNode : IDisposable
{
    // A publication or a cluster's view fits this first; a longer one is
    // asked again at its length.
    private const int Published = 64 * 1024;

    // Room for every object's sentence beside the act's own.
    private const int Sentence = 1024;

    private readonly RemoteHandle _handle;

    private bool _disposed;

    internal RemoteNode(RemoteHandle handle)
    {
        _handle = handle;
    }

    /// <summary>
    /// The node's publication, the text its file holds, and its revision, in
    /// <paramref name="published"/>; false with why in
    /// <paramref name="reason"/> where the node did not answer.
    /// </summary>
    public bool TryPublication(
        [NotNullWhen(true)] out RemotePublished? published,
        [NotNullWhen(false)] out string? reason)
    {
        RemoteGathered fetched = Fetched(RemoteFollows.Node);

        if (fetched is RemotePublished read)
        {
            published = read;
            reason = null;
            return true;
        }

        published = null;
        reason = fetched switch
        {
            RemoteUnanswered unanswered => unanswered.Said,
            RemotePublished or RemoteGathersNone or null => throw new InvalidOperationException(
                "the runtime answered a node's own publication as a cluster's"),
        };
        return false;
    }

    /// <summary>
    /// The cluster's view the node gathers — a node declaring the monitoring
    /// role — the text a publication file holds, and its revision: 0 and
    /// empty until its first view; or the node's refusal where it gathers
    /// none, so its own publication is the one to follow; or why where it
    /// did not answer or refused this caller.
    /// </summary>
    public RemoteGathered Cluster()
    {
        return Fetched(RemoteFollows.Cluster);
    }

    /// <summary>What the follow of <paramref name="follows"/> has told once
    /// it has told more than <paramref name="seen"/> times, or after
    /// <paramref name="timeout"/>: following <see cref="RemoteFollows.Answered"/>,
    /// its <see cref="RemoteFollow.Follows"/> says which the node's answer
    /// decided. The follow starts with the first wait, and a handle follows
    /// what its first wait names.</summary>
    /// <exception cref="InvalidOperationException">A later wait named
    /// another: the runtime's refusal, a defect of the caller's.</exception>
    public RemoteFollow Wait(RemoteFollows follows, ulong seen, TimeSpan timeout)
    {
        if (!Enter())
        {
            return new RemoteFollow(seen, 0, false, RemoteFollows.Answered, "disposed");
        }

        try
        {
            Span<byte> reason = stackalloc byte[RuntimeRemotes.Report];
            XmipStatus status = RuntimeExports.RemoteWait(
                _handle,
                (uint)follows,
                seen,
                (uint)Math.Clamp(timeout.TotalMilliseconds, 0, uint.MaxValue),
                out ulong told,
                out ulong revision,
                out byte reachable,
                out uint followed,
                reason,
                (nuint)reason.Length,
                out nuint length);
            string why = RuntimeRemotes.Said(reason, length);

            return status == XmipStatus.Ok
                ? new RemoteFollow(
                    told, revision, reachable != 0, (RemoteFollows)followed, why)
                : throw new InvalidOperationException(
                    $"the runtime answered a remote wait with {status}: {why}");
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>
    /// Ask the node to take <paramref name="action"/> — a typed identifier of
    /// section 30 — on each of <paramref name="objects"/> of the node at
    /// <paramref name="node"/>, each what it is called there and the state
    /// its asker found it in, in one call (<c>xmip_remote_act_v1</c>), as the
    /// identity this side's certificate proves — or, for
    /// <paramref name="caller"/>, a caller this process holds, relayed: the
    /// node vouches for it and admits the act by its own role (section 17;
    /// ADR-0009, amendment 2026-11-01); null for this side.
    /// <see cref="XmipStatus.Ok"/> with what came of each in
    /// <paramref name="results"/>, in the objects' order — per object
    /// <see cref="XmipStatus.Ok"/> taken; <see cref="XmipStatus.Again"/>
    /// asked: written to Xmip Storage at the node's door and not taken yet,
    /// its node taking it as soon as it runs (ADR-0014, amendment
    /// 2026-11-13); <see cref="XmipStatus.Auth"/> refused by role, or no
    /// one; <see cref="XmipStatus.NotFound"/> refused by the node, the object
    /// no longer what it was found as among the reasons;
    /// <see cref="XmipStatus.Invalid"/> no action Xmip declares;
    /// <see cref="XmipStatus.Io"/> Xmip Storage did not answer — and the
    /// sentence. <see cref="XmipStatus.Unavailable"/>, nothing in
    /// <paramref name="results"/> and the reason in
    /// <paramref name="reason"/>, where the node did not answer.
    /// </summary>
    public XmipStatus Act(
        HeldCaller? caller, string node, uint action,
        IReadOnlyList<(string Target, string Expected)> objects,
        out IReadOnlyList<(string Target, XmipStatus Status, string Said)> results,
        out string reason)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(objects);

        results = [];
        reason = "disposed";

        if (!Enter())
        {
            return XmipStatus.Unavailable;
        }

        try
        {
            string asked = JsonSerializer.Serialize(
                [.. objects.Select(one => new ActAskedWire(one.Target, one.Expected))],
                OperateJson.Default.ActAskedWireArray);

            // An act is never asked twice: room for every object's sentence.
            ActAnswer acted = NativeOnce.Ask<Acting, ActAnswer>(
                new Acting(_handle, caller?.Handle ?? 0, node, action, asked),
                RuntimeRemotes.Report + (objects.Count * Sentence),
                static (acting, into, out length) => RuntimeExports.RemoteAct(
                    acting.Remote,
                    acting.Caller,
                    acting.Node,
                    acting.Action,
                    acting.Objects,
                    into,
                    (nuint)into.Length,
                    out length),
                static (_, status, said) => status == XmipStatus.Ok
                    ? new ActAnswer(status, Results(said), string.Empty)
                    : new ActAnswer(status, [], Encoding.UTF8.GetString(said)));

            results = acted.Results;
            reason = acted.Reason;
            return acted.Status;
        }
        finally
        {
            Exit();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        // Ends the follow and wakes every wait; the handle is freed once the
        // last call in flight has returned.
        RuntimeExports.RemoteEnd(_handle);
        _handle.Dispose();
    }

    // What came of each object, in the order asked.
    private static IReadOnlyList<(string Target, XmipStatus Status, string Said)> Results(
        ReadOnlySpan<byte> json)
    {
        ActResultsWire read = OperateJson.Read(json, OperateJson.Default.ActResultsWire);

        return [.. read.Results.Select(one => (
            OperateJson.Text(one.Target), (XmipStatus)one.Status, OperateJson.Text(one.Said)))];
    }

    // The node's own publication or the cluster's view it gathers, read
    // whole: the two calls answer alike, but for the cluster's refusal.
    [SuppressMessage("Style", "IDE0072:Add missing cases",
        Justification = "XmipStatus is extensible: a module may add values.")]
    private RemoteGathered Fetched(RemoteFollows which)
    {
        ulong revision = 0;

        if (!Enter())
        {
            return new RemoteUnanswered("disposed");
        }

        try
        {
            Fetching fetching = new()
            {
                Remote = _handle,
                Which = which,
                Revision = new Span<ulong>(ref revision),
            };
            (XmipStatus status, string text) = NativeAnswer.Ask<Fetching, (XmipStatus, string)>(
                fetching,
                Published,
                static (asked, into, out length) => asked.Which == RemoteFollows.Cluster
                    ? RuntimeExports.RemoteCluster(
                        asked.Remote,
                        into,
                        (nuint)into.Length,
                        out length,
                        out asked.Revision[0])
                    : RuntimeExports.RemotePublication(
                        asked.Remote,
                        into,
                        (nuint)into.Length,
                        out length,
                        out asked.Revision[0]),
                static (_, status, read) => (status, Encoding.UTF8.GetString(read)));

            return status switch
            {
                XmipStatus.Ok => new RemotePublished(text, revision),
                XmipStatus.Unavailable => new RemoteUnanswered(text),
                XmipStatus.Unsupported when which == RemoteFollows.Cluster =>
                    new RemoteGathersNone(text),
                _ => throw new InvalidOperationException(
                    $"the runtime answered a remote {which} read with {status}"),
            };
        }
        finally
        {
            Exit();
        }
    }

    // A call crosses only while the node is not disposed, the handle held
    // until it returns.
    private bool Enter()
    {
        return !Volatile.Read(ref _disposed) && HandleHold.Enter(_handle);
    }

    private void Exit()
    {
        HandleHold.Exit(_handle);
    }

    // What an act is asked with.
    private readonly record struct Acting(
        RemoteHandle Remote, ulong Caller, string Node, uint Action, string Objects);

    // What came of an act: each object's result where it was taken, else why
    // not.
    private readonly record struct ActAnswer(
        XmipStatus Status,
        IReadOnlyList<(string Target, XmipStatus Status, string Said)> Results,
        string Reason);

    // What a read of a publication is asked with, and where its revision is
    // put.
    private readonly ref struct Fetching
    {
        internal RemoteHandle Remote { get; init; }
        internal RemoteFollows Which { get; init; }
        internal Span<ulong> Revision { get; init; }
    }
}
