using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 11 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: Events,
/// subscribed from .NET (ADR-0065 clause 2). Which Events a filter matches,
/// whether the subscriber may see them, the queue and the audit are
/// <c>xmip-core-event</c>'s, forwarded by the runtime's library; this binds
/// each call once for every .NET program and decides none of it.
/// </summary>
/// <remarks>
/// The hub is the process's: a subscription here hears what is published in
/// the process that loaded the library — a node started in it, or a
/// <see cref="Publish"/> — and, where that node is in a cluster, what every
/// other node raises (ADR-0065, amendment 2026-10-02). No argument names the
/// subscriber: it is the account this process runs as, resolved through the
/// Parties of the node serving in the process (ADR-0019, amendment
/// 2026-11-11), so where no node serves — and no export lets one serve in
/// this program's process yet — a subscription is refused, and draining and
/// call back are untested (open problem 66). Its Party is then authorized by
/// the policy this program hands the hub (<see cref="AuthorizeBy"/>); no node
/// hands its own yet (open problem 67). Every call may be made from any
/// thread.
/// </remarks>
public sealed partial class RuntimeEvents
{
    // The gate's sentence fits in this; a longer one is cut, as a refusal
    // is one sentence.
    private const int Said = 1024;

    // A list of members not heard is this long or less, nearly always.
    private const int Listing = 4096;

    // Every policy handed to the hub, kept for the library's life, and what
    // guards the list. The hub may be calling the one it holds on another
    // thread while the next is handed, so a policy replaced is never freed:
    // freeing it was a use after free (open problem 66). The C++, Java and
    // Python bindings keep theirs the same way.
    private static readonly Lock s_policyGate = new();
    private static readonly List<GCHandle> s_policies = [];

    internal RuntimeEvents()
    {
    }

    /// <summary>Section 11's symbols, which a runtime must export.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.EventSubscribeEntrypoint,
        OperateAbi.EventNextEntrypoint,
        OperateAbi.EventBatchFreeEntrypoint,
        OperateAbi.EventListenEntrypoint,
        OperateAbi.EventUnsubscribeEntrypoint,
        OperateAbi.EventPublishEntrypoint,
        OperateAbi.EventAuthorizeEntrypoint,
        OperateAbi.EventBatchUnheardEntrypoint,
        OperateAbi.EventUnheardEntrypoint,
    ];

    /// <summary>
    /// Hand this process's hub <paramref name="decide"/> as its policy, the
    /// only one it has while no node hands its own (open problem 67): asked of
    /// each attempt to subscribe,
    /// it answers allow (<see langword="true"/>), deny
    /// (<see langword="false"/>) or no opinion (<see langword="null"/>), and
    /// nothing having an opinion is a refusal. It replaces the policy handed
    /// before, which is kept, never freed, since the hub may still be asking
    /// it; <see langword="null"/> hands none. Called on the subscribing
    /// thread; an exception it throws is no opinion.
    /// </summary>
    public void AuthorizeBy(Func<EventAuthorization, bool?>? decide)
    {
        GCHandle kept = decide is null ? default : GCHandle.Alloc(decide);
        XmipStatus status;

        // Kept before the hub is handed it, so it is never asked of a handle
        // that is not.
        if (kept.IsAllocated)
        {
            lock (s_policyGate)
            {
                s_policies.Add(kept);
            }
        }

        unsafe
        {
            status = decide is null
                ? RuntimeExports.EventAuthorize(null, null)
                : RuntimeExports.EventAuthorize(
                    &EventCallbacks.Decide, (void*)GCHandle.ToIntPtr(kept));
        }

        EventAnswer.Refused(status, "the policy");
    }

    /// <summary>Whether <paramref name="decide"/>, handed before, is still
    /// kept for the hub to ask.</summary>
    internal static bool Keeps(Func<EventAuthorization, bool?> decide)
    {
        lock (s_policyGate)
        {
            return s_policies.Exists(handle => ReferenceEquals(handle.Target, decide));
        }
    }

    /// <summary>
    /// The members of the cluster this process's hub does not hear now: what
    /// a listening subscription, which has no drain, asks.
    /// </summary>
    public IReadOnlyList<UnheardRecord> Unheard()
    {
        return NativeAnswer.Ask(
            0,
            Listing,
            static (_, into, out length) =>
                RuntimeExports.EventUnheard(into, (nuint)into.Length, out length),
            static (_, status, json) =>
            {
                EventAnswer.Refused(status, "a list");
                return UnheardRecord.Read(
                    OperateJson.Read(json, OperateJson.Default.UnheardListWire).Unheard);
            });
    }

    /// <summary>
    /// Subscribe this process, as the Party the account it runs as proves to
    /// be, to what <paramref name="filter"/> asks for, through a queue of
    /// <paramref name="capacity"/> Events (0: the runtime's default), drained
    /// with <see cref="EventSubscription.Next"/>. <paramref name="program"/>
    /// and <paramref name="directory"/> say where the subscription, its
    /// deliveries and its refusals are audited, as <see cref="RuntimeAudit"/>'s
    /// do; null or empty lets the capability decide.
    /// </summary>
    /// <exception cref="UnauthorizedAccessException">No node serving in this
    /// process holds its account as a Party, or the authorization gate refused
    /// the Party; the message is the sentence that refused it.</exception>
    /// <exception cref="ArgumentException">The runtime refused what was asked:
    /// a filter Party that is not a UUID, or an outcome it does not
    /// define.</exception>
    public EventSubscription Subscribe(
        string program,
        string? directory,
        EventFilter? filter = null,
        int capacity = 0)
    {
        return Open(program, directory, filter, capacity, null);
    }

    /// <summary>
    /// Subscribe as <see cref="Subscribe"/> does, and have
    /// <paramref name="heard"/> called with each Event, one at a time, on a
    /// thread the runtime starts for this subscription and never on the
    /// publisher's. An exception it throws is caught before the runtime, and
    /// kept as <see cref="EventSubscription.Fault"/>.
    /// </summary>
    /// <exception cref="UnauthorizedAccessException">As
    /// <see cref="Subscribe"/>.</exception>
    /// <exception cref="ArgumentException">As <see cref="Subscribe"/>.</exception>
    public EventSubscription Listen(
        string program,
        string? directory,
        Action<EventRecord> heard,
        EventFilter? filter = null,
        int capacity = 0)
    {
        ArgumentNullException.ThrowIfNull(heard);

        return Open(program, directory, filter, capacity, new EventListening(heard));
    }

    /// <summary>
    /// Hand <paramref name="record"/> to every matching subscription in this
    /// process; how many queues took it. An empty <see cref="EventRecord.Id"/>
    /// is minted and a time of 0 is now. Never waits for a subscriber.
    /// </summary>
    /// <exception cref="ArgumentException">The runtime refused it: an empty
    /// type or scope, an action or outcome it does not define, an odd
    /// diagnostic, or an identifier that is not a UUID.</exception>
    public int Publish(EventRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        EventAnswer.Refused(RuntimeExports.EventPublish(record, out nuint delivered), "an Event");
        return checked((int)delivered);
    }
}
