using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// What a surface asks of the Instances it lists — a Work Process's, a Receive
/// Location's and a Send Location's (runtime-model.md section 22; ADR-0066,
/// amendments 2026-11-25 and 2026-12-09) — in the words every surface uses:
/// the Instances view's address and <c>Get-XmipInstance</c>'s parameters are
/// these names, as <c>xmip instances</c>'s are <c>--location</c>,
/// <c>--kind</c>, its argument and <c>--instance</c>. Where the drill stands
/// — any step of an Instance's URI, a cluster, a node, a Port, a Definition
/// or one Instance, and every Instance at or beneath it (ADR-0066, amendment
/// 2026-12-09) — the kind, the Definition, one Instance and the order:
/// written once, in the runtime
/// (<c>operate::surface::instance_query</c>), which <c>xmip instances</c>
/// asks and every .NET surface asks here. Newest started first unless asked
/// otherwise, the identifier breaking a tie (ADR-0066, amendment 2026-12-08;
/// the owner: "The instances, sorted by id does not help").
/// </summary>
public sealed record WorkProcessInstanceQuery
{
    /// <summary>Full-population lifecycle presentation within this query's scope.</summary>
    public ProcessMonitor Lifecycle(WorkProcessInstanceList listed)
    {
        ArgumentNullException.ThrowIfNull(listed);
        string entries = ListQuery.Listed(listed.WorkProcesses, "work_process_instances", Write,
            writer =>
            {
                writer.WriteStartArray("process_populations");
                foreach (ProcessPopulationRecord population in listed.Populations)
                {
                    writer.WriteStartObject();
                    writer.WriteString("node", population.Node);
                    writer.WriteString("cluster", population.Cluster);
                    writer.WriteString("work_process", population.WorkProcess);
                    if (population.Lifecycle is { } facts)
                    {
                        writer.WritePropertyName("lifecycle");
                        facts.WriteTo(writer);
                    }
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
            });
        JsonDocument? answer = null;
        try
        {
            return ListQuery.TryAsked(NounList.Instances, entries, JsonText.Document(Question),
                out answer, out _)
                ? Read(answer.RootElement).Lifecycle : ProcessMonitor.Unknown;
        }
        finally
        {
            answer?.Dispose();
        }
    }
    /// <summary>The columns a list is ordered by, in the order a reader shows
    /// them; the first, when each started, is the default, newest first. The
    /// runtime's (<c>xmip_list_columns_v1</c>).</summary>
    public static IReadOnlyList<string> Columns =>
        RuntimeLibrary.Rules.Sentences.Columns(NounList.Instances);

    /// <summary>Where the drill stands: any step of an Instance's URI
    /// (<see cref="UriStepRecord.Uri"/>), and every Instance at or beneath it;
    /// without its node, the same on every node.</summary>
    public string? Location { get; init; }

    /// <summary>One kind of Instance, by the runtime's word:
    /// <c>work-process</c>, <c>receive-location</c> or <c>send-location</c>; null is
    /// every kind.</summary>
    public string? Kind { get; init; }

    /// <summary>One Definition, by its configured name: a Work Process, a
    /// Receive Location or a Send Location.</summary>
    public string? WorkProcess { get; init; }

    /// <summary>One Instance, by its identifier.</summary>
    public string? Instance { get; init; }

    /// <summary>A column of <see cref="Columns"/>; null is when each
    /// started.</summary>
    public string? Sort { get; init; }

    /// <summary>ascending or descending; null is the column's own: greatest
    /// first for a time, ascending for a word.</summary>
    public string? Order { get; init; }

    /// <summary>
    /// The Work Processes of <paramref name="listed"/> this query selects, in
    /// the order listed, each with only the Instance it names where it names
    /// one, its Instances in the order asked; a Work Process left with none
    /// of it is left out. The runtime's choice (<c>XMIP_LIST_INSTANCES</c>).
    /// False, with its REFUSED sentence in <paramref name="refusal"/>, for a
    /// sort that is no column or an order that is neither word.
    /// </summary>
    public bool TryApply(
        WorkProcessInstanceList listed,
        [NotNullWhen(true)] out IReadOnlyList<WorkProcessInstances>? chosen,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(listed);

        IReadOnlyList<WorkProcessInstances> processes = listed.WorkProcesses;

        if (!TryAsked(processes, out Answered? answered, out refusal))
        {
            chosen = null;
            return false;
        }

        chosen =
            [.. answered.Places.Select(one => Narrowed(processes[one.Place], one.Instances))];
        return true;
    }

    /// <summary>
    /// Every Instance of <paramref name="listed"/> this query selects, with its
    /// Work Process, in the order asked, across Work Processes and nodes: the
    /// one table every surface lists them in. The runtime's order
    /// (<c>XMIP_LIST_INSTANCES</c>). False, with its REFUSED sentence in
    /// <paramref name="refusal"/>, as <see cref="TryApply"/>.
    /// </summary>
    public bool TryOrdered(
        WorkProcessInstanceList listed,
        [NotNullWhen(true)]
        out IReadOnlyList<(WorkProcessInstances Process, WorkProcessInstanceRecord Instance)>?
            ordered,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(listed);

        IReadOnlyList<WorkProcessInstances> processes = listed.WorkProcesses;

        if (!TryAsked(processes, out Answered? answered, out refusal))
        {
            ordered = null;
            return false;
        }

        ordered =
        [
            .. answered.Ordered.Select(at =>
                (processes[at.Place], processes[at.Place].Instances[at.Instance])),
        ];
        return true;
    }

    /// <summary>The column <paramref name="listed"/> is ordered by as this
    /// query asks, and whether greatest first: the runtime's, which knows each
    /// column's own direction. False, with its REFUSED sentence in
    /// <paramref name="refusal"/>, as <see cref="TryApply"/>.</summary>
    public bool TrySortedAs(
        WorkProcessInstanceList listed,
        out (string Column, bool Descending) sorted,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(listed);

        if (!TryAsked(listed.WorkProcesses, out Answered? answered, out refusal))
        {
            sorted = default;
            return false;
        }

        sorted = (answered.Column, answered.Descending);
        return true;
    }

    /// <summary>The one Instance this query names among
    /// <paramref name="listed"/>, with its Work Process; null where it names
    /// none, none is listed, or the query is refused.</summary>
    public (WorkProcessInstances Process, WorkProcessInstanceRecord Instance)? One(
        WorkProcessInstanceList listed)
    {
        return !string.IsNullOrWhiteSpace(Instance)
            && TryApply(listed, out IReadOnlyList<WorkProcessInstances>? chosen, out _)
            && chosen.Count > 0
                ? (chosen[0], chosen[0].Instances[0])
                : null;
    }

    // The runtime's answer over `processes`: each chosen Work Process with its
    // chosen Instances in the order asked, and every chosen Instance in it.
    private bool TryAsked(
        IReadOnlyList<WorkProcessInstances> processes,
        [NotNullWhen(true)] out Answered? answered,
        [NotNullWhen(false)] out string? refusal)
    {
        return ListQuery.TryAnswer<WorkProcessInstances, Answered>(
            NounList.Instances,
            (processes, [.. processes]),
            ("work_process_instances", Write),
            Question,
            Read,
            out answered,
            out refusal);
    }

    private void Question(Utf8JsonWriter writer)
    {
        ListQuery.Text(writer, "location", Location);
        ListQuery.Text(writer, "kind", Kind);
        ListQuery.Text(writer, "work_process", WorkProcess);
        ListQuery.Text(writer, "instance", Instance);
        ListQuery.Text(writer, "sort", Sort);
        ListQuery.Text(writer, "order", Order);
    }

    // A Work Process with the Instances chosen of it, in the order asked.
    private static WorkProcessInstances Narrowed(WorkProcessInstances process, int[] places)
    {
        return process with { Instances = [.. places.Select(at => process.Instances[at])] };
    }

    // The answer: each chosen Work Process's place and the places of its
    // chosen Instances, side by side; and every chosen Instance as its Work
    // Process's place and its own, in order.
    private static Answered Read(JsonElement answer)
    {
        int[][] instances =
        [
            .. answer.GetProperty("instances").EnumerateArray()
                .Select(places => places.EnumerateArray().Select(at => at.GetInt32()).ToArray()),
        ];
        (int, int)[] ordered =
        [
            .. answer.GetProperty("ordered").EnumerateArray()
                .Select(pair => (pair[0].GetInt32(), pair[1].GetInt32())),
        ];

        return new Answered(
            [.. ListQuery.Places(answer, "places").Select((place, at) => (place, instances[at]))],
            ordered,
            answer.GetProperty("column").GetString() ?? string.Empty,
            answer.GetProperty("descending").GetBoolean(),
            answer.TryGetProperty("lifecycle", out JsonElement lifecycle)
                ? ProcessMonitor.Parse(lifecycle.GetRawText()) : ProcessMonitor.Unknown);
    }

    // One Work Process in section 29's JSON: the members the query reads.
    private static void Write(Utf8JsonWriter writer, WorkProcessInstances process)
    {
        writer.WriteString("node", process.Node);
        writer.WriteString("kind", process.Kind);
        writer.WriteString("work_process", process.WorkProcess);
        writer.WriteString("port", process.Port);
        if (process.LifecycleFacts is { } lifecycle)
        {
            writer.WritePropertyName("lifecycle");
            lifecycle.WriteTo(writer);
        }
        writer.WriteStartArray("instances");
        foreach (WorkProcessInstanceRecord one in process.Instances)
        {
            writer.WriteStartObject();
            writer.WriteString("instance", one.Instance);
            writer.WriteString("state", one.State);
            writer.WriteString("waits_for", one.WaitsFor);
            if (one.Until is { } until)
            {
                writer.WriteNumber("until_unix_nanos", ListQuery.Nanos(until));
            }
            if (one.ExpectedCompletion is { } expected)
            {
                writer.WriteNumber("expected_completion_unix_nanos", ListQuery.Nanos(expected));
            }
            writer.WriteNumber("started_unix_nanos", ListQuery.Nanos(one.Started));
            if (one.Stopped is { } stopped)
            {
                writer.WriteNumber("stopped_unix_nanos", ListQuery.Nanos(stopped));
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // What the runtime answered, read whole.
    private sealed record Answered(
        (int Place, int[] Instances)[] Places,
        (int Place, int Instance)[] Ordered,
        string Column,
        bool Descending,
        ProcessMonitor Lifecycle);
}
