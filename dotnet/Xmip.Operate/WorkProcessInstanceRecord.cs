using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Xmip.Operate;

/// <summary>
/// Why a Xmip URI stays text in the records below, past CA1054 and CA1056.
/// </summary>
internal static class XmipUriText
{
    /// <summary>The reason, said once.</summary>
    internal const string Kept =
        "A Xmip URI is the runtime's text, each name as configured, spaces and all: "
        + "System.Uri would escape it, and every surface shows and keys it as written.";
}

/// <summary>
/// One entry of an Instance's history of Messages (ADR-0066, amendment
/// 2026-11-25): <c>observe::InstanceHandled</c>, read from the JSON section
/// 29 writes.
/// </summary>
/// <param name="At">When.</param>
/// <param name="What">What happened to the Message: <c>started</c>,
/// <c>arrived</c>, <c>due</c>, <c>made</c>, <c>published</c>, <c>failed</c>,
/// <c>resumed</c> or <c>dismissed</c>, the runtime's word.</param>
/// <param name="Message">The Message's identifier.</param>
/// <param name="Journey">The Journey of the turn's identifier.</param>
public sealed record InstanceHandledRecord(
    DateTimeOffset At, string What, string Message, string Journey);

/// <summary>
/// One step of a complete Xmip URI, as a person drills it (ADR-0066,
/// amendment 2026-12-09): <c>operate::surface::instance_uri::UriStep</c>,
/// read from the JSON section 29 writes.
/// </summary>
/// <param name="Kind">What it names: <c>cluster</c>, <c>node</c>, or the
/// artifact's segment word — <c>ReceivePort</c>, <c>ReceiveLocation</c>,
/// <c>WorkProcess</c>, <c>SendPort</c>, <c>SendLocation</c>,
/// <c>Instance</c>.</param>
/// <param name="Shown">Its segments as a person reads them, the name as
/// configured: <c>WorkProcess/Order in parts</c>.</param>
/// <param name="Uri">The URI up to and including it: where a drill on it
/// stands.</param>
/// <param name="Title">What it is and what lies beneath it: its
/// tooltip.</param>
[SuppressMessage("Design", "CA1054:URI-like parameters should not be strings",
    Justification = XmipUriText.Kept)]
[SuppressMessage("Design", "CA1056:URI-like properties should not be strings",
    Justification = XmipUriText.Kept)]
public sealed record UriStepRecord(string Kind, string Shown, string Uri, string Title);

/// <summary>
/// One step of an Instance's path (ADR-0066, amendment 2026-12-09):
/// <c>observe::InstanceHop</c>, read from the JSON section 29 writes.
/// </summary>
/// <param name="Step"><c>received</c>, <c>work-processed</c> or <c>sent</c>,
/// the runtime's word.</param>
/// <param name="Node">The node that took it.</param>
/// <param name="Definition">The Receive Location, the Work Process or the
/// Send Location, by its configured name.</param>
/// <param name="Port">Its Location's Port: a step received, the Receive
/// Port; a step sent, the Send Port whose Send Location sent it; empty for
/// any other.</param>
/// <param name="Message">The Message, by its identifier.</param>
/// <param name="Journey">The Journey it took the step on; empty for a
/// Message received.</param>
/// <param name="At">When.</param>
/// <param name="Said">The step in words — <c>received at OrdersIn on
/// RX1</c> — the runtime's (<c>operate::surface::instance_path</c>).</param>
/// <param name="Uri">The URI of its Definition on the node that took it:
/// where a drill on the step goes (<c>operate::surface::instance_uri</c>).</param>
[SuppressMessage("Design", "CA1054:URI-like parameters should not be strings",
    Justification = XmipUriText.Kept)]
[SuppressMessage("Design", "CA1056:URI-like properties should not be strings",
    Justification = XmipUriText.Kept)]
public sealed record InstanceHopRecord(
    string Step,
    string Node,
    string Definition,
    string Port,
    string Message,
    string Journey,
    DateTimeOffset At,
    string Said,
    string Uri);

/// <summary>
/// One Instance of a Work Process, a Receive Location or a Send Location
/// (runtime-model.md section 22; ADR-0066, amendments 2026-11-25 and
/// 2026-12-09): <c>observe::WorkProcessInstance</c>, read from the JSON section
/// 29 writes. Every surface names it by <see cref="Uri"/>, its complete Xmip
/// URI, each of <see cref="UriSteps"/> a place to drill to (the owner,
/// 2026-12-09: <i>A guid does not tell a person what it is. A complete Xmip
/// Uri does, drillable</i>).
/// </summary>
/// <param name="Node">The node that runs its Definition.</param>
/// <param name="Kind"><c>work-process</c>, <c>receive-location</c> or
/// <c>send-location</c>, the runtime's word.</param>
/// <param name="WorkProcess">The Definition, by its configured name: the Work
/// Process, the Receive Location or the Send Location.</param>
/// <param name="Instance">Its identifier: the Journey of the Message that
/// started it; a Receive Location's, the Message received; a Send
/// Location's, the Journey it was sent on.</param>
/// <param name="Uri">Its complete Xmip URI: the cluster, the node, a
/// Location's Port, its Definition by kind and name, then
/// <c>Instance/</c> and its identifier. The runtime's
/// (<c>operate::surface::instance_uri</c>).</param>
/// <param name="UriSteps">Each step of it, top first, each a place to drill
/// to with its tooltip.</param>
/// <param name="State"><c>running</c>, <c>waiting</c>, <c>failed</c>,
/// <c>dismissed</c> or <c>completed</c>, the runtime's word.</param>
/// <param name="WaitsFor"><c>message</c>, <c>time</c>, <c>message or
/// time</c>, or empty.</param>
/// <param name="Until">Its earliest deadline, or null.</param>
/// <param name="Correlations">Each Correlation it holds a key in, and the
/// key.</param>
/// <param name="Code">The error no scope caught, empty where it has not
/// failed.</param>
/// <param name="Reason">Why, in words.</param>
/// <param name="FailedBy">The Journey whose turn failed it: what an
/// operator's Resume or Dismiss names; empty where it has not failed.</param>
/// <param name="Values">Its own values, by name.</param>
/// <param name="History">The Messages it handled, oldest first.</param>
/// <param name="Earlier">How many entries of its history came before those
/// kept.</param>
/// <param name="Path">Each step its Messages took, oldest first.</param>
/// <param name="PathShown">That, as every surface shows it: each step's node,
/// by its name — <c>RX1 › WP1 › TX3</c>. The runtime's
/// (<c>operate::surface::instance_path</c>).</param>
/// <param name="PathTitle">The tooltip beside it, each step in words; a text
/// surface lists them beneath it.</param>
/// <param name="Updated">When Xmip Storage last wrote it.</param>
/// <param name="Started">When it started: what every surface lists it by,
/// newest first (ADR-0066, amendment 2026-12-08).</param>
/// <param name="Stopped">When it stopped running — completed, failed or
/// dismissed — or null while it runs or waits. Work Processes use Storage's
/// Instance-write stamp, including the finishing turn; Locations use their hop.</param>
/// <param name="Duration">How long it ran, to when it stopped or to when the
/// list was read.</param>
/// <param name="DurationSaid">That, as a person reads it: the runtime's words
/// (<c>operate::surface::english::lasted</c>).</param>
[SuppressMessage("Design", "CA1054:URI-like parameters should not be strings",
    Justification = XmipUriText.Kept)]
[SuppressMessage("Design", "CA1056:URI-like properties should not be strings",
    Justification = XmipUriText.Kept)]
public sealed record WorkProcessInstanceRecord(
    string Node,
    string Kind,
    string WorkProcess,
    string Instance,
    string Uri,
    IReadOnlyList<UriStepRecord> UriSteps,
    string State,
    string WaitsFor,
    DateTimeOffset? Until,
    IReadOnlyList<KeyValuePair<string, string>> Correlations,
    string Code,
    string Reason,
    string FailedBy,
    IReadOnlyList<KeyValuePair<string, string>> Values,
    IReadOnlyList<InstanceHandledRecord> History,
    ulong Earlier,
    IReadOnlyList<InstanceHopRecord> Path,
    string PathShown,
    string PathTitle,
    DateTimeOffset Updated,
    DateTimeOffset Started,
    DateTimeOffset? Stopped,
    TimeSpan Duration,
    string DurationSaid)
{
    /// <summary>A supported remaining-path estimate, distinct from the next timer.</summary>
    public DateTimeOffset? ExpectedCompletion { get; init; }
}

/// <summary>
/// One Definition's Instances on one node — a Work Process's, a Receive
/// Location's or a Send Location's — and the Messages that failed in its queue:
/// <c>observe::WorkProcessInstances</c>. A failed Message is a
/// <see cref="XmipFailedMessageRecord"/> whose port is empty: it waits at the Work
/// Process, and takes the acts every failed Message takes.
/// </summary>
/// <param name="Node">The node that runs it.</param>
/// <param name="Kind"><c>work-process</c>, <c>receive-location</c> or
/// <c>send-location</c>, the runtime's word.</param>
/// <param name="KindName">That, as a person reads it: <c>Work Process</c>,
/// <c>Receive Location</c> or <c>Send Location</c>. The runtime's
/// (<c>operate::surface::instance_uri::kind_name</c>).</param>
/// <param name="WorkProcess">The Definition, by its configured name.</param>
/// <param name="Port">The Port a Location belongs to — a Receive Location's
/// Receive Port, a Send Location's Send Port — empty for a Work
/// Process.</param>
/// <param name="Uri">The Definition's complete Xmip URI on its node.</param>
/// <param name="UriSteps">Each step of it, top first, each a place to drill
/// to with its tooltip.</param>
/// <param name="FailedCount">How many Messages that failed wait in its queue
/// now.</param>
/// <param name="Failed">The oldest of them, oldest first.</param>
/// <param name="Instances">Its Instances, as its node published them; a
/// surface orders them by the one query, newest started first.</param>
[SuppressMessage("Design", "CA1054:URI-like parameters should not be strings",
    Justification = XmipUriText.Kept)]
[SuppressMessage("Design", "CA1056:URI-like properties should not be strings",
    Justification = XmipUriText.Kept)]
public sealed record WorkProcessInstances(
    string Node,
    string Kind,
    string KindName,
    string WorkProcess,
    string Port,
    string Uri,
    IReadOnlyList<UriStepRecord> UriSteps,
    ulong FailedCount,
    IReadOnlyList<XmipFailedMessageRecord> Failed,
    IReadOnlyList<WorkProcessInstanceRecord> Instances)
{
    /// <summary>Opaque native facts forwarded when a scoped native query is asked.</summary>
    public JsonElement? LifecycleFacts { get; init; }
}

/// <summary>
/// The Instances of the Work Processes, Receive Locations and Send Locations a
/// node or a publication carries.
/// </summary>
/// <param name="WorkProcesses">Each Work Process's, by node and Work
/// Process.</param>
public sealed record WorkProcessInstanceList(IReadOnlyList<WorkProcessInstances> WorkProcesses)
{
    /// <summary>Storage-backed populations, independent of recent Instance windows.</summary>
    public IReadOnlyList<ProcessPopulationRecord> Populations { get; init; } = [];
    /// <summary>Full-population lifecycle facts, independently of the recent rows.</summary>
    public ProcessMonitor Lifecycle { get; init; } = ProcessMonitor.Unknown;
    /// <summary>No Work Process.</summary>
    public static WorkProcessInstanceList Empty { get; } = new([]);

    /// <summary>Every Instance listed, Work Process by Work Process.</summary>
    public IEnumerable<WorkProcessInstanceRecord> Instances =>
        WorkProcesses.SelectMany(process => process.Instances);

    /// <summary>The list section 29 wrote.</summary>
    public static WorkProcessInstanceList Parse(ReadOnlySpan<byte> json)
    {
        InstancesWire wire = OperateJson.Read(json, OperateJson.Default.InstancesWire);

        return new WorkProcessInstanceList([.. wire.WorkProcessInstances.Select(Process)])
        {
            Lifecycle = wire.Lifecycle ?? ProcessMonitor.Unknown,
            Populations = wire.ProcessPopulations ?? [],
        };
    }

    private static WorkProcessInstances Process(WorkProcessWire process)
    {
        string node = OperateJson.Text(process.Node);
        string kind = OperateJson.Text(process.Kind);
        string name = OperateJson.Text(process.WorkProcess);

        return new WorkProcessInstances(
            node,
            kind,
            OperateJson.Text(process.KindName),
            name,
            OperateJson.Text(process.Port),
            OperateJson.Text(process.Uri),
            Steps(process.UriSteps),
            process.FailedCount,
            [
                .. process.Failed.Select(failed =>
                    XmipFailedMessageList.Record(node, string.Empty, failed)),
            ],
            [.. process.Instances.Select(one => Instance((node, kind, name), one))])
        {
            LifecycleFacts = process.Lifecycle?.Clone(),
        };
    }

    private static WorkProcessInstanceRecord Instance(
        (string Node, string Kind, string Name) of, InstanceWire one)
    {
        return new WorkProcessInstanceRecord(
            of.Node,
            of.Kind,
            of.Name,
            OperateJson.Text(one.Instance),
            OperateJson.Text(one.Uri),
            Steps(one.UriSteps),
            OperateJson.Text(one.State),
            OperateJson.Text(one.WaitsFor),
            one.UntilUnixNanos is long until ? Operator.FromNanos(until) : null,
            OperateJson.Pairs(one.Correlations),
            OperateJson.Text(one.Code),
            OperateJson.Text(one.Reason),
            OperateJson.Text(one.FailedBy),
            OperateJson.Pairs(one.Values),
            [
                .. one.History.Select(entry => new InstanceHandledRecord(
                    Operator.FromNanos(entry.AtUnixNanos),
                    OperateJson.Text(entry.What),
                    OperateJson.Text(entry.Message),
                    OperateJson.Text(entry.Journey))),
            ],
            one.Earlier,
            [
                .. one.Path.Select(hop => new InstanceHopRecord(
                    OperateJson.Text(hop.Step),
                    OperateJson.Text(hop.Node),
                    OperateJson.Text(hop.Definition),
                    OperateJson.Text(hop.Port),
                    OperateJson.Text(hop.Message),
                    OperateJson.Text(hop.Journey),
                    Operator.FromNanos(hop.AtUnixNanos),
                    OperateJson.Text(hop.Said),
                    OperateJson.Text(hop.Uri))),
            ],
            OperateJson.Text(one.PathShown),
            OperateJson.Text(one.PathTitle),
            Operator.FromNanos(one.UpdatedUnixNanos),
            Operator.FromNanos(one.StartedUnixNanos),
            one.StoppedUnixNanos is long stopped ? Operator.FromNanos(stopped) : null,
            TimeSpan.FromTicks((long)(one.DurationNanos / 100)),
            OperateJson.Text(one.Duration))
        {
            ExpectedCompletion = one.ExpectedCompletionUnixNanos is long expected
                ? Operator.FromNanos(expected) : null,
        };
    }

    // A URI's steps, top first: what a list and an Instance carry.
    private static UriStepRecord[] Steps(IReadOnlyList<UriStepWire> steps)
    {
        return
        [
            .. steps.Select(step => new UriStepRecord(
                OperateJson.Text(step.Kind),
                OperateJson.Text(step.Shown),
                OperateJson.Text(step.Uri),
                OperateJson.Text(step.Title))),
        ];
    }
}
