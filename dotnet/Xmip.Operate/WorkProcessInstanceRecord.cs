using System.Text.Json;

namespace Xmip.Operate;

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
/// dismissed — or null while it runs or waits.</param>
/// <param name="Duration">How long it ran, to when it stopped or to when the
/// list was read.</param>
/// <param name="DurationSaid">That, as a person reads it: the runtime's words
/// (<c>operate::surface::english::lasted</c>).</param>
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
    string DurationSaid);

/// <summary>
/// One Definition's Instances on one node — a Work Process's, a Receive
/// Location's or a Send Location's — and the Messages that failed in its queue:
/// <c>observe::WorkProcessInstances</c>. A failed Message is a
/// <see cref="FailedMessageRecord"/> whose port is empty: it waits at the Work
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
public sealed record WorkProcessInstances(
    string Node,
    string Kind,
    string KindName,
    string WorkProcess,
    string Port,
    string Uri,
    IReadOnlyList<UriStepRecord> UriSteps,
    ulong FailedCount,
    IReadOnlyList<FailedMessageRecord> Failed,
    IReadOnlyList<WorkProcessInstanceRecord> Instances);

/// <summary>
/// The Instances of the Work Processes, Receive Locations and Send Locations a
/// node or a publication carries.
/// </summary>
/// <param name="WorkProcesses">Each Work Process's, by node and Work
/// Process.</param>
public sealed record WorkProcessInstanceList(IReadOnlyList<WorkProcessInstances> WorkProcesses)
{
    /// <summary>No Work Process.</summary>
    public static WorkProcessInstanceList Empty { get; } = new([]);

    /// <summary>Every Instance listed, Work Process by Work Process.</summary>
    public IEnumerable<WorkProcessInstanceRecord> Instances =>
        WorkProcesses.SelectMany(process => process.Instances);

    /// <summary>The list section 29 wrote.</summary>
    public static WorkProcessInstanceList Parse(ReadOnlyMemory<byte> json)
    {
        using JsonDocument answer = JsonDocument.Parse(json);

        return new WorkProcessInstanceList(
        [
            .. answer.RootElement.GetProperty("work_process_instances")
                .EnumerateArray()
                .Select(Process),
        ]);
    }

    private static WorkProcessInstances Process(JsonElement process)
    {
        string node = Text(process, "node");
        string kind = Text(process, "kind");
        string name = Text(process, "work_process");

        return new WorkProcessInstances(
            node,
            kind,
            Text(process, "kind_name"),
            name,
            Text(process, "port"),
            Text(process, "uri"),
            Steps(process),
            process.GetProperty("failed_count").GetUInt64(),
            [
                .. process.GetProperty("failed").EnumerateArray().Select(failed =>
                    new FailedMessageRecord(
                        node,
                        string.Empty,
                        Text(failed, "journey"),
                        failed.GetProperty("sequence").GetUInt64(),
                        Text(failed, "reason"))),
            ],
            [.. process.GetProperty("instances").EnumerateArray().Select(one => Instance(
                (node, kind, name), one))]);
    }

    private static WorkProcessInstanceRecord Instance(
        (string Node, string Kind, string Name) of, JsonElement one)
    {
        JsonElement until = one.GetProperty("until_unix_nanos");
        JsonElement stopped = one.GetProperty("stopped_unix_nanos");

        return new WorkProcessInstanceRecord(
            of.Node,
            of.Kind,
            of.Name,
            Text(one, "instance"),
            Text(one, "uri"),
            Steps(one),
            Text(one, "state"),
            Text(one, "waits_for"),
            until.ValueKind == JsonValueKind.Number ? Operator.FromNanos(until.GetInt64()) : null,
            Pairs(one.GetProperty("correlations")),
            Text(one, "code"),
            Text(one, "reason"),
            Text(one, "failed_by"),
            Pairs(one.GetProperty("values")),
            [
                .. one.GetProperty("history").EnumerateArray().Select(entry =>
                    new InstanceHandledRecord(
                        Operator.FromNanos(entry.GetProperty("at_unix_nanos").GetInt64()),
                        Text(entry, "what"),
                        Text(entry, "message"),
                        Text(entry, "journey"))),
            ],
            one.GetProperty("earlier").GetUInt64(),
            [
                .. one.GetProperty("path").EnumerateArray().Select(hop =>
                    new InstanceHopRecord(
                        Text(hop, "step"),
                        Text(hop, "node"),
                        Text(hop, "definition"),
                        Optional(hop, "port"),
                        Text(hop, "message"),
                        Optional(hop, "journey"),
                        Operator.FromNanos(hop.GetProperty("at_unix_nanos").GetInt64()),
                        Text(hop, "said"),
                        Text(hop, "uri"))),
            ],
            Text(one, "path_shown"),
            Text(one, "path_title"),
            Operator.FromNanos(one.GetProperty("updated_unix_nanos").GetInt64()),
            Operator.FromNanos(one.GetProperty("started_unix_nanos").GetInt64()),
            stopped.ValueKind == JsonValueKind.Number
                ? Operator.FromNanos(stopped.GetInt64())
                : null,
            TimeSpan.FromTicks((long)(one.GetProperty("duration_nanos").GetUInt64() / 100)),
            Text(one, "duration"));
    }

    // A URI's steps, top first: what a list and an Instance carry.
    private static UriStepRecord[] Steps(JsonElement element)
    {
        return
        [
            .. element.GetProperty("uri_steps").EnumerateArray().Select(step =>
                new UriStepRecord(
                    Text(step, "kind"),
                    Text(step, "shown"),
                    Text(step, "uri"),
                    Text(step, "title"))),
        ];
    }

    private static string Text(JsonElement element, string name)
    {
        return element.GetProperty(name).GetString() ?? string.Empty;
    }

    // A member section 29 may leave out where it holds nothing.
    private static string Optional(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out JsonElement value)
            ? value.GetString() ?? string.Empty
            : string.Empty;
    }

    private static KeyValuePair<string, string>[] Pairs(JsonElement pairs)
    {
        return DeadMessageList.Pairs(pairs);
    }
}
