using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The Instances of each Work Process as every surface lists them
/// (runtime-model.md section 22; ADR-0066, amendment 2026-11-25): a snapshot
/// lists what its publication carries — each Instance's state, keys, values
/// and history, and the Messages that failed in its queue — the gate passes
/// the list through, the one query narrows it by where, Work Process and
/// Instance and orders it, newest started first unless a column sorts it
/// (ADR-0066, amendment 2026-12-08), a Send Location's beside them chosen by its
/// kind with the path its Messages took (ADR-0066, amendment 2026-12-09),
/// and a Message that failed there takes
/// the act every failed Message takes, which a snapshot declines (ADR-0014,
/// amendment 2026-11-13).
/// </summary>
public sealed class WorkProcessInstanceSurfaceTest : IDisposable
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's processing and receiving nodes, by what each declares.
    private static readonly string s_processing =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("work-processing")}";
    private static readonly string s_receiving =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("receiving")}";

    private readonly TestFolder _scratch = new("instances");

    private string Audit => _scratch.Inside("audit");

    [Fact]
    public void ASnapshotListsWhatItsPublicationCarries()
    {
        using SnapshotOperator snapshot = Over();
        WorkProcessInstanceList listed = snapshot.WorkProcessInstances();

        WorkProcessInstances order = listed.WorkProcesses.Single(process =>
            process.WorkProcess == "Order in parts");
        Assert.Equal((s_processing, 1ul), (order.Node, order.FailedCount));
        Assert.Equal(["i-1", "i-2"], order.Instances.Select(one => one.Instance));
        string orderUri = $"{s_processing}/WorkProcess/Order%20in%20parts";
        Assert.Equal(orderUri, order.Uri);
        Assert.Equal(
            [$"{orderUri}/Instance/i-1", $"{orderUri}/Instance/i-2"],
            order.Instances.Select(one => one.Uri));
        WorkProcessInstanceRecord waiting = order.Instances[0];
        Assert.Equal(("waiting", "message or time"), (waiting.State, waiting.WaitsFor));
        Assert.Equal([new("Order", "A-1001")], waiting.Correlations);
        Assert.Equal([new("Delivered", "1")], waiting.Values);
        Assert.Equal("started", Assert.Single(waiting.History).What);
        WorkProcessInstanceRecord failed = order.Instances[1];
        Assert.Equal(("failed", "offline", "j-1"), (failed.State, failed.Code, failed.FailedBy));
        Assert.Equal("j-1", Assert.Single(order.Failed).Journey);
        Assert.Equal(3, listed.Instances.Count());
    }

    [Fact]
    public void TheQueryNarrowsByWhereWorkProcessAndInstance()
    {
        using SnapshotOperator snapshot = Over();
        WorkProcessInstanceList listed = snapshot.WorkProcessInstances();

        Assert.Equal(2, Applied(new WorkProcessInstanceQuery(), listed).Count);
        Assert.Equal(
            ["Order in parts"],
            Applied(new WorkProcessInstanceQuery { Location = s_processing }, listed)
                .Select(process => process.WorkProcess));
        Assert.Equal(
            ["Returns"],
            Applied(new WorkProcessInstanceQuery { WorkProcess = "Returns" }, listed)
                .Select(process => process.WorkProcess));
        (WorkProcessInstances process, WorkProcessInstanceRecord one) =
            new WorkProcessInstanceQuery { Instance = "i-2" }.One(listed)
                ?? throw new InvalidOperationException("not found");
        Assert.Equal(("Order in parts", "failed"), (process.WorkProcess, one.State));
        Assert.Null(new WorkProcessInstanceQuery { Instance = "none" }.One(listed));
        WorkProcessInstanceQuery elsewhere = new()
        {
            Location = s_receiving,
            WorkProcess = "Order in parts",
        };
        Assert.Empty(Applied(elsewhere, listed));
    }

    [Fact]
    public void InstancesAreNewestStartedFirstOrAsAColumnSortsThemTheIdentifierLast()
    {
        using SnapshotOperator snapshot = Over();
        WorkProcessInstanceList listed = snapshot.WorkProcessInstances();
        string[] Ids(WorkProcessInstanceQuery query)
        {
            Assert.True(
                query.TryOrdered(
                    listed,
                    out IReadOnlyList<
                        (WorkProcessInstances Process, WorkProcessInstanceRecord Instance)>?
                        ordered,
                    out string? no),
                no);
            return [.. ordered.Select(one => one.Instance.Instance)];
        }

        (string, bool) Sorted(WorkProcessInstanceQuery query)
        {
            Assert.True(
                query.TrySortedAs(listed, out (string, bool) sorted, out string? no), no);
            return sorted;
        }

        WorkProcessInstanceQuery newest = new();
        Assert.Equal(["i-2", "i-3", "i-1"], Ids(newest));
        Assert.Equal(("started", true), Sorted(newest));
        WorkProcessInstanceQuery byName = new() { Sort = "name" };
        Assert.Equal(["i-1", "i-2", "i-3"], Ids(byName));
        Assert.Equal(("name", false), Sorted(byName));
        Assert.Equal(
            ["i-1", "i-3", "i-2"],
            Ids(new WorkProcessInstanceQuery { Sort = "duration" }));
        WorkProcessInstanceQuery oldest = new() { Sort = "started", Order = "ascending" };
        Assert.Equal(
            ["i-1", "i-2"],
            Applied(oldest, listed)[0].Instances.Select(one => one.Instance));
        WorkProcessInstanceRecord failed = listed.Instances.Single(one => one.Instance == "i-2");
        Assert.Equal((TimeSpan.FromSeconds(1), "1s"), (failed.Duration, failed.DurationSaid));
        Assert.False(new WorkProcessInstanceQuery { Sort = "turns" }
            .TryOrdered(listed, out _, out string? refused));
        Assert.StartsWith("REFUSED", refused, StringComparison.Ordinal);
    }

    // What the query chooses of listed, asserted to be chosen.
    private static IReadOnlyList<WorkProcessInstances> Applied(
        WorkProcessInstanceQuery query, WorkProcessInstanceList listed)
    {
        Assert.True(
            query.TryApply(listed, out IReadOnlyList<WorkProcessInstances>? chosen, out string? no),
            no);
        return chosen;
    }

    [Fact]
    public void TheQueryChoosesAKindByItsWordAndASendLocationsInstanceSaysItsPath()
    {
        string sent =
            $"[[work_process_instances]]\nnode = \"{s_processing}\"\nkind = \"send-location\"\n"
            + "work_process = \"BillingHttps\"\nport = \"Billing\"\n"
            + Instance("j-9", "state = \"completed\"\nstarted_unix_nanos = 500000000\n"
                + "stopped_unix_nanos = 600000000\n")
            + "[[work_process_instances.instances.path]]\nstep = \"sent\"\n"
            + $"node = \"{s_processing}\"\ndefinition = \"BillingHttps\"\nport = \"Billing\"\n"
            + "message = \"m-9\"\njourney = \"j-9\"\nat_unix_nanos = 600000000\n";
        using SnapshotOperator snapshot = Over(sent);
        WorkProcessInstanceList listed = snapshot.WorkProcessInstances();
        string[] Names(string? kind) =>
            [.. Applied(new WorkProcessInstanceQuery { Kind = kind }, listed)
                .Select(process => process.WorkProcess)];

        Assert.Equal(["Order in parts", "Returns", "BillingHttps"], Names(null));
        Assert.Equal(["Order in parts", "Returns"], Names("work-process"));
        Assert.Equal(["BillingHttps"], Names("send-location"));
        Assert.Empty(Names("receive-location"));
        Assert.False(new WorkProcessInstanceQuery { Kind = "dead-message" }
            .TryApply(listed, out _, out string? refused));
        Assert.StartsWith("REFUSED", refused, StringComparison.Ordinal);
        WorkProcessInstances billing = listed.WorkProcesses[2];
        Assert.Equal(("send-location", "Send Location"), (billing.Kind, billing.KindName));
        WorkProcessInstanceRecord one = Assert.Single(billing.Instances);
        string name = s_processing[(s_processing.LastIndexOf('/') + 1)..];
        string billingUri = $"{s_processing}/SendPort/Billing/SendLocation/BillingHttps";
        Assert.Equal(($"{billingUri}/Instance/j-9", name), (one.Uri, one.PathShown));
        Assert.Equal($"sent by Billing through BillingHttps on {name}", one.PathTitle);
        InstanceHopRecord hop = Assert.Single(one.Path);
        Assert.Equal(("Billing", billingUri), (hop.Port, hop.Uri));
        UriStepRecord port = one.UriSteps[2];
        Assert.Equal(("SendPort", $"{s_processing}/SendPort/Billing"), (port.Kind, port.Uri));
        Assert.StartsWith("The Send Port Billing", port.Title, StringComparison.Ordinal);
        Assert.Equal(
            [s_cluster.Scope, s_processing, port.Uri, billingUri, one.Uri],
            one.UriSteps.Select(step => step.Uri));
    }

    [Fact]
    public void TheGatePassesTheListAndAFailedMessageTakesTheJourneysResume()
    {
        ProgramAudit audit = new("Xmip.Surface.Test", Audit);
        using SnapshotOperator inner = Over();
        using RoleContext operating = new(Role.Operator, RoleAssignment.ProcessCaller());
        GatedOperator gated = new(inner, operating, audit);

        Assert.Equal(
            inner.WorkProcessInstances().Instances.Count(),
            gated.WorkProcessInstances().Instances.Count());

        ObjectActed taken = TestActions.Resume(gated, s_processing, "j-1", "operator");
        Assert.Equal(SnapshotOperator.NotActed, taken.Said);
        using SnapshotOperator absent = new(_scratch.Inside("absent.xmip"));
        Assert.Empty(absent.WorkProcessInstances().WorkProcesses);
    }

    public void Dispose()
    {
        _scratch.Dispose();
    }

    // Order in parts on the work processing node: one Instance waiting, one failed
    // by a Message that waits in its queue; Returns on the receiving node; and
    // `more`, where a test adds to them.
    private SnapshotOperator Over(string more = "")
    {
        string file = _scratch.Inside($"snapshot-{Guid.NewGuid():N}.xmip");
        File.WriteAllText(
            file,
            $"node = \"{s_cluster.Scope}\"\n"
            + $"[[work_process_instances]]\nnode = \"{s_processing}\"\n"
            + "work_process = \"Order in parts\"\nfailed_count = 1\n"
            + Instance("i-1", "state = \"waiting\"\nwaits_for = \"message or time\"\n"
                + "until_unix_nanos = 9000000000\ncorrelations = [[\"Order\", \"A-1001\"]]\n"
                + "values = [[\"Delivered\", \"1\"]]\nstarted_unix_nanos = 1000000000\n")
            + "[[work_process_instances.instances.history]]\nat_unix_nanos = 1000000000\n"
            + "what = \"started\"\nmessage = \"m-1\"\njourney = \"j-0\"\n"
            + Instance("i-2", "state = \"failed\"\ncode = \"offline\"\n"
                + "reason = \"the unit cannot reach its stock\"\nfailed_by = \"j-1\"\n"
                + "started_unix_nanos = 3000000000\nstopped_unix_nanos = 4000000000\n")
            + "[[work_process_instances.failed]]\njourney = \"j-1\"\nsequence = 7\n"
            + "reason = \"Order in parts threw offline\"\n"
            + $"[[work_process_instances]]\nnode = \"{s_receiving}\"\nwork_process = \"Returns\"\n"
            + Instance("i-3", "state = \"completed\"\nstarted_unix_nanos = 2000000000\n"
                + "stopped_unix_nanos = 5000000000\n")
            + more);

        return new SnapshotOperator(file);
    }

    private static string Instance(string id, string rest)
    {
        return $"[[work_process_instances.instances]]\ninstance = \"{id}\"\n{rest}"
            + "updated_unix_nanos = 5000000000\n";
    }
}
