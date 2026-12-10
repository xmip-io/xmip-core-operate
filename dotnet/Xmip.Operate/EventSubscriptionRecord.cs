
namespace Xmip.Operate;

/// <summary>
/// One Event subscription as a node's hub holds it (ADR-0065, amendment
/// 2026-09-29): <c>observe::EventSubscription</c>, read from the JSON section 11
/// writes. <see cref="Node"/> and <see cref="Id"/> together name it.
/// </summary>
/// <param name="Node">The node whose hub holds it:
/// <c>xmip:///&lt;cluster&gt;/node/&lt;name&gt;</c>.</param>
/// <param name="Id">Its number in that hub.</param>
/// <param name="Subscriber">The Party subscribed, by the name it was declared
/// with — what an operator reads; empty where it was declared with none.</param>
/// <param name="Party">The Party subscribed, by its UUID.</param>
/// <param name="Action">What its filter asks for, in words.</param>
/// <param name="Scope">What its filter reaches.</param>
/// <param name="State">Its state as the runtime words it: active or paused.</param>
/// <param name="Paused">Whether its delivery is held.</param>
/// <param name="Queued">Events waiting in its queue.</param>
/// <param name="Capacity">How many its queue holds.</param>
/// <param name="Delivered">Events handed over since it was made.</param>
/// <param name="Missed">Matching Events a full queue refused since it was made.</param>
/// <param name="Since">When it was made.</param>
public sealed record EventSubscriptionRecord(
    string Node,
    ulong Id,
    string Subscriber,
    string Party,
    string Action,
    string Scope,
    string State,
    bool Paused,
    ulong Queued,
    ulong Capacity,
    ulong Delivered,
    ulong Missed,
    DateTimeOffset Since) : IActionable
{
    /// <summary>An Event subscription:
    /// <see cref="ObjectTypeNumber.EventSubscription"/>.</summary>
    public ushort TypeNumber => ObjectTypeNumber.EventSubscription;

    /// <summary>Its number on its node, as text.</summary>
    public string Target => Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// The subscriptions a hub or a publication carries, and the members of the
/// cluster their nodes do not hear now. The links that carry Events between
/// nodes are the cluster's, never listed and never acted on (ADR-0065,
/// amendment 2026-10-02).
/// </summary>
/// <param name="EventSubscriptions">The Event subscriptions, by node and number.</param>
/// <param name="Unheard">The members not heard, each said in one line.</param>
public sealed record EventSubscriptionList(
    IReadOnlyList<EventSubscriptionRecord> EventSubscriptions,
    IReadOnlyList<UnheardRecord> Unheard)
{
    /// <summary>No subscription, nobody unheard.</summary>
    public static EventSubscriptionList Empty { get; } = new([], []);

    /// <summary>The list section 11 wrote.</summary>
    public static EventSubscriptionList Parse(ReadOnlySpan<byte> json)
    {
        EventSubscriptionsWire wire =
            OperateJson.Read(json, OperateJson.Default.EventSubscriptionsWire);

        return new EventSubscriptionList(
            [.. wire.EventSubscriptions.Select(Record)], UnheardRecord.Read(wire.Unheard));
    }

    private static EventSubscriptionRecord Record(EventSubscriptionWire entry)
    {
        return new EventSubscriptionRecord(
            OperateJson.Text(entry.Node),
            entry.Id,
            OperateJson.Text(entry.Subscriber),
            OperateJson.Text(entry.Party),
            OperateJson.Text(entry.Action),
            OperateJson.Text(entry.Scope),
            OperateJson.Text(entry.State),
            entry.Paused,
            entry.Queued,
            entry.Capacity,
            entry.Delivered,
            entry.Missed,
            Operator.FromNanos(entry.SinceUnixNanos));
    }
}
