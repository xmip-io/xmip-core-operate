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
/// One Instance of a Work Process (runtime-model.md section 22; ADR-0066,
/// amendment 2026-11-25): <c>observe::WorkProcessInstance</c>, read from the
/// JSON section 29 writes. <see cref="Node"/>, <see cref="WorkProcess"/> and
/// <see cref="Instance"/> together name it; every surface heads it with
/// <see cref="Heading"/>, its tooltip <see cref="HeadingTitle"/> (ADR-0066,
/// amendment 2026-12-08).
/// </summary>
/// <param name="Node">The node that runs its Work Process.</param>
/// <param name="WorkProcess">The Work Process, by its configured name.</param>
/// <param name="Instance">Its identifier: the Journey of the Message that
/// started it.</param>
/// <param name="Heading">What every surface heads it with: its kind, its
/// Work Process's name, then its identifier — <c>Work Process Order in parts
/// · 0198…</c>. The runtime's (<c>operate::surface::instance_heading</c>).</param>
/// <param name="HeadingTitle">The tooltip beside the heading, saying what each
/// part is; a text surface shows it beside the heading.</param>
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
/// <param name="Turns">How many turns it has taken.</param>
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
    string WorkProcess,
    string Instance,
    string Heading,
    string HeadingTitle,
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
    ulong Turns,
    DateTimeOffset Updated,
    DateTimeOffset Started,
    DateTimeOffset? Stopped,
    TimeSpan Duration,
    string DurationSaid);

/// <summary>
/// One Work Process's Instances on one node, and the Messages that failed in
/// its queue: <c>observe::WorkProcessInstances</c>. A failed Message is a
/// <see cref="FailedMessageRecord"/> whose port is empty: it waits at the Work
/// Process, and takes the acts every failed Message takes.
/// </summary>
/// <param name="Node">The node that runs it.</param>
/// <param name="WorkProcess">The Work Process, by its configured name.</param>
/// <param name="FailedCount">How many Messages that failed wait in its queue
/// now.</param>
/// <param name="Failed">The oldest of them, oldest first.</param>
/// <param name="Instances">Its Instances, as its node published them; a
/// surface orders them by the one query, newest started first.</param>
public sealed record WorkProcessInstances(
    string Node,
    string WorkProcess,
    ulong FailedCount,
    IReadOnlyList<FailedMessageRecord> Failed,
    IReadOnlyList<WorkProcessInstanceRecord> Instances);

/// <summary>
/// The Instances of the Work Processes a node or a publication carries.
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
    public static WorkProcessInstanceList Parse(ReadOnlySpan<byte> json)
    {
        InstancesWire wire = OperateJson.Read(json, OperateJson.Default.InstancesWire);

        return new WorkProcessInstanceList([.. wire.WorkProcessInstances.Select(Process)]);
    }

    private static WorkProcessInstances Process(WorkProcessWire process)
    {
        string node = OperateJson.Text(process.Node);
        string name = OperateJson.Text(process.WorkProcess);

        return new WorkProcessInstances(
            node,
            name,
            process.FailedCount,
            [
                .. process.Failed.Select(failed =>
                    FailedMessageList.Record(node, string.Empty, failed)),
            ],
            [.. process.Instances.Select(one => Instance(node, name, one))]);
    }

    private static WorkProcessInstanceRecord Instance(string node, string name, InstanceWire one)
    {
        return new WorkProcessInstanceRecord(
            node,
            name,
            OperateJson.Text(one.Instance),
            OperateJson.Text(one.Heading),
            OperateJson.Text(one.HeadingTitle),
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
            one.Turns,
            Operator.FromNanos(one.UpdatedUnixNanos),
            Operator.FromNanos(one.StartedUnixNanos),
            one.StoppedUnixNanos is long stopped ? Operator.FromNanos(stopped) : null,
            TimeSpan.FromTicks((long)(one.DurationNanos / 100)),
            OperateJson.Text(one.Duration));
    }
}
