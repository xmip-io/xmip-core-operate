namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeInstances"/> crosses section 29 to the runtime this
/// estate built and back (runtime-model.md section 22; ADR-0066, amendment
/// 2026-11-25): no node runs in a test's process, so no Work Process is
/// listed; and a publication's Instances are read with their state, values,
/// path, history and the Messages that failed in each one's queue, a
/// Receive Location's beside a Work Process's (ADR-0066, amendment
/// 2026-12-09). What a turn
/// keeps and how a failed Instance is resumed is the runtime's and tested
/// there; these prove the crossing.
/// </summary>
public sealed class RuntimeInstancesTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's work processing node, by what it declares.
    private static readonly string s_node =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("work-processing")}";

    [Fact]
    public void NoNodeRunsHereSoNoWorkProcessIsListed()
    {
        Assert.Empty(RuntimeRulesTest.Instances.Standing(s_node, string.Empty, 0).WorkProcesses);
        Assert.Empty(
            RuntimeRulesTest.Instances.Standing(string.Empty, "Order in parts", 1).WorkProcesses);
    }

    [Fact]
    public void APublicationsInstancesAreRead()
    {
        string text =
            $"node = \"{s_cluster.Scope}\"\n"
            + $"[[work_process_instances]]\nnode = \"{s_node}\"\n"
            + "work_process = \"Order in parts\"\nfailed_count = 1\n"
            + "[[work_process_instances.instances]]\ninstance = \"i-1\"\nstate = \"waiting\"\n"
            + "waits_for = \"message or time\"\nuntil_unix_nanos = 9000000000\n"
            + "correlations = [[\"Order\", \"A-1001\"]]\n"
            + "values = [[\"Ordered\", \"3\"], [\"Delivered\", \"1\"]]\n"
            + "updated_unix_nanos = 5000000000\n"
            + "started_unix_nanos = 1000000000\nstopped_unix_nanos = 4000000000\n"
            + "[[work_process_instances.instances.history]]\nat_unix_nanos = 1000000000\n"
            + "what = \"started\"\nmessage = \"m-1\"\njourney = \"j-0\"\n"
            + "[[work_process_instances.instances.path]]\nstep = \"received\"\n"
            + $"node = \"{s_node}\"\ndefinition = \"OrdersIn\"\nport = \"Orders\"\n"
            + "message = \"m-1\"\nat_unix_nanos = 900000000\n"
            + "[[work_process_instances.instances.path]]\nstep = \"work-processed\"\n"
            + $"node = \"{s_node}\"\ndefinition = \"Order in parts\"\nmessage = \"m-1\"\n"
            + "journey = \"j-0\"\nat_unix_nanos = 1000000000\n"
            + "[[work_process_instances.failed]]\njourney = \"j-1\"\nsequence = 7\n"
            + "reason = \"Order in parts threw offline\"\n"
            + $"[[work_process_instances]]\nnode = \"{s_node}\"\nkind = \"receive-location\"\n"
            + "work_process = \"OrdersIn\"\nport = \"Orders\"\n"
            + "[[work_process_instances.instances]]\ninstance = \"m-1\"\nstate = \"completed\"\n"
            + "started_unix_nanos = 900000000\nstopped_unix_nanos = 900000000\n";

        Publication read = RuntimeRulesTest.Published(text);
        IReadOnlyList<WorkProcessInstances> lists = read.WorkProcessInstances.WorkProcesses;
        Assert.Equal(2, lists.Count);
        WorkProcessInstances process = lists[0];
        WorkProcessInstanceRecord one = Assert.Single(process.Instances);
        XmipFailedMessageRecord failed = Assert.Single(process.Failed);

        Assert.Equal((s_node, "Order in parts", 1ul), (process.Node, process.WorkProcess,
            process.FailedCount));
        Assert.Equal(("work-process", "Work Process"), (process.Kind, process.KindName));
        Assert.Equal(("i-1", "waiting", "message or time"), (one.Instance, one.State,
            one.WaitsFor));
        // Named by the runtime: its complete Xmip URI, each step a place to
        // drill to with its tooltip (ADR-0066, amendment 2026-12-09).
        string processUri = $"{s_node}/WorkProcess/Order%20in%20parts";
        Assert.Equal((processUri, string.Empty), (process.Uri, process.Port));
        Assert.Equal($"{processUri}/Instance/i-1", one.Uri);
        Assert.Equal(
            ["cluster", "node", "WorkProcess", "Instance"],
            one.UriSteps.Select(step => step.Kind));
        Assert.Equal(
            [s_cluster.Scope, s_node, processUri, one.Uri],
            one.UriSteps.Select(step => step.Uri));
        Assert.Equal("WorkProcess/Order in parts", one.UriSteps[2].Shown);
        Assert.StartsWith(
            "The Work Process Order in parts", one.UriSteps[2].Title, StringComparison.Ordinal);
        Assert.Equal(process.UriSteps, one.UriSteps.Take(3));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(9), one.Until);
        Assert.Equal([new("Order", "A-1001")], one.Correlations);
        Assert.Equal([new("Ordered", "3"), new("Delivered", "1")], one.Values);
        // Where its Messages went, node by node: the runtime's words
        // (ADR-0066, amendment 2026-12-09).
        Assert.Equal("work-process", one.Kind);
        Assert.Equal(["received", "work-processed"], one.Path.Select(hop => hop.Step));
        Assert.Equal(("OrdersIn", string.Empty), (one.Path[0].Definition, one.Path[0].Journey));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1), one.Path[1].At);
        Assert.Equal(one.PathTitle, string.Join(" › ", one.Path.Select(hop => hop.Said)));
        string name = s_node[(s_node.LastIndexOf('/') + 1)..];
        Assert.Equal($"{name} › {name}", one.PathShown);
        Assert.Equal(
            $"received at OrdersIn on {name} › work-processed by Order in parts on {name}",
            one.PathTitle);
        // When it started and stopped, and how long it ran in the runtime's
        // words (ADR-0066, amendment 2026-12-08).
        DateTimeOffset? stopped = DateTimeOffset.FromUnixTimeSeconds(4);
        Assert.Equal((DateTimeOffset.FromUnixTimeSeconds(1), stopped), (one.Started, one.Stopped));
        Assert.Equal((TimeSpan.FromSeconds(3), "3s"), (one.Duration, one.DurationSaid));
        InstanceHandledRecord started = Assert.Single(one.History);
        Assert.Equal(("started", "m-1", "j-0"), (started.What, started.Message, started.Journey));
        Assert.Equal(("j-1", 7ul, string.Empty), (failed.Journey, failed.Sequence,
            failed.SendPort));
        WorkProcessInstanceRecord received = Assert.Single(lists[1].Instances);
        Assert.Equal(("receive-location", "Receive Location"), (lists[1].Kind, lists[1].KindName));
        string ordersIn = $"{s_node}/ReceivePort/Orders/ReceiveLocation/OrdersIn";
        Assert.Equal($"{ordersIn}/Instance/m-1", received.Uri);
        Assert.Equal(ordersIn, one.Path[0].Uri);
        Assert.Equal(processUri, one.Path[1].Uri);
        Assert.Equal(
            (string.Empty, "No step of its Messages is kept yet."),
            (received.PathShown, received.PathTitle));
        Assert.Equal([one, received], read.WorkProcessInstances.Instances);
    }
}
