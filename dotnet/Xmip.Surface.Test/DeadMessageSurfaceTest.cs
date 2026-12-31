using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The Dead Message Queues as every surface lists them and replays from them
/// (ADR-0052, amendment 2026-10-01): a snapshot lists what its publication
/// carries — each entry's gate verdicts, promoted properties and declines in
/// the order written — and declines the Replay, which is asked at a node's
/// door (ADR-0014, amendment 2026-11-13); the one query drills, filters and
/// sorts; Replay is a Message's action, applying where it has no Journey;
/// and a Replay from elsewhere passes the one role check, taken as the
/// proven caller and never the name given (ADR-0009, amendment 2026-10-03).
/// </summary>
public sealed class DeadMessageSurfaceTest : IDisposable
{
    // The caller the runtime proved, this process's account, as it names it.
    private static readonly string s_me = RoleAssignment.ProcessCaller()?.Name ?? "nobody";

    // The name a caller claims, which no act may carry.
    private const string Claimed = "claimed-by-the-caller";

    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's receiving and work processing nodes, by what each declares.
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_processor = s_cluster.WithRole("work-processing");
    private static readonly string s_receiving = $"{s_cluster.Scope}/node/{s_receiver}";

    // A Message's Replay, by the identifier the runtime declares.
    private static uint Replay => TestActions.Of(ObjectTypeNumber.Message, "replay");

    private readonly TestFolder _scratch = new("dead");

    private string Audit => _scratch.Inside("audit");

    [Fact]
    public void ASnapshotListsWhatItsPublicationCarriesAndDeclinesTheReplay()
    {
        using SnapshotOperator surface = Over();

        XmipDeadMessageList listed = surface.DeadMessages();
        Assert.Equal(3, listed.DeadMessages.Count);
        XmipDeadMessageRecord invoice = listed.DeadMessages.Single(entry => entry.Message == "m-2");
        Assert.Equal(
            (s_receiving, 2ul, "orders"),
            (invoice.Node, invoice.Sequence, invoice.ReceiveLocation));
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(2_000), invoice.Received);
        Assert.Equal(
            [new("schema", "valid"), new("signature", "valid")], invoice.Validation);
        Assert.Equal([new("MessageType", "Invoice")], invoice.Promoted);
        Assert.Equal(
            [new("structured", "MessageType is Invoice, not json"), new("edi", "paused")],
            invoice.Declines);

        ObjectActed declined = Assert.Single(
            surface.Act(Replay, [invoice], "alice", caller: null));

        Assert.False(declined.Applied);
        Assert.Equal(Acted.Refused, declined.Outcome);
        Assert.Equal(SnapshotOperator.NotActed, declined.Said);
    }

    [Fact]
    public void TheQueryDrillsFiltersAndSorts()
    {
        using SnapshotOperator snapshot = Over();
        IReadOnlyList<XmipDeadMessageRecord> all = snapshot.DeadMessages().DeadMessages;

        Assert.Equal(["m-1", "m-2", "m-3"], Applied(new XmipDeadMessageQuery(), all).Select(Id));
        Assert.Equal(
            ["m-1", "m-2"],
            Applied(new XmipDeadMessageQuery { Location = s_receiving }, all).Select(Id));
        Assert.Equal(
            ["m-2"],
            Applied(new XmipDeadMessageQuery { Location = s_receiving, Message = "m-2" }, all)
                .Select(Id));
        Assert.Equal(
            ["m-2", "m-1", "m-3"],
            Applied(new XmipDeadMessageQuery { Sort = "declines", Order = "descending" }, all)
                .Select(Id));
        Assert.Equal(
            ["m-3"],
            Applied(new XmipDeadMessageQuery { Pattern = $"*/{s_processor}" }, all).Select(Id));
        Assert.Equal(
            ["m-1"],
            Applied(new XmipDeadMessageQuery { Pattern = "*/dead-message/m-1" }, all).Select(Id));
        Assert.Equal(s_cluster.Name, XmipDeadMessageQuery.Cluster(all[0]));
        Assert.Equal(s_receiver, XmipDeadMessageQuery.NodeName(all[0]));

        Assert.False(
            new XmipDeadMessageQuery { Sort = "mood" }.TryApply(all, out _, out string? refused));
        Assert.StartsWith("REFUSED", refused, StringComparison.Ordinal);
    }

    // What the query chooses of all, asserted to be chosen.
    private static IReadOnlyList<XmipDeadMessageRecord> Applied(
        XmipDeadMessageQuery query, IReadOnlyList<XmipDeadMessageRecord> all)
    {
        Assert.True(
            query.TryApply(
                all, out IReadOnlyList<XmipDeadMessageRecord>? chosen, out string? no),
            no);
        return chosen;
    }

    [Fact]
    public void ReplayIsAMessagesActionAndAppliesWhereItHasNoJourney()
    {
        ObjectType message = RuntimeLibrary.Rules.Actions.Of(ObjectTypeNumber.Message)
            ?? throw new InvalidOperationException("the runtime declares no Message");
        Assert.Contains(
            message.Actions,
            action => action.Word == "replay" && action.Kind == ActionKind.Act);

        using SnapshotOperator snapshot = Over();
        XmipDeadMessageRecord kept = snapshot.DeadMessages().DeadMessages[0];
        Assert.Equal(
            (ObjectTypeNumber.Message, kept.Message, ObjectState.NoJourney),
            (kept.TypeNumber, kept.Target, kept.State));
        ActionPreview preview = RuntimeLibrary.Rules.Actions.Preview(Replay, [kept]);
        Assert.Equal(1, preview.Acts);
        Assert.True(Assert.Single(preview.Objects).Applies);
        Assert.Empty(RuntimeLibrary.Section(
            static rules => rules.DeadMessages, RuntimeDeadMessages.Entrypoints)
            .Standing(s_receiving).DeadMessages);
    }

    [Fact]
    public void TheGateRefusesAnObserverAndAnUnprovenCallerAndTakesAnOperatorAsProven()
    {
        ProgramAudit audit = new("Xmip.Surface.Test", Audit);
        using SnapshotOperator inner = Over();
        XmipDeadMessageRecord kept = inner.DeadMessages().DeadMessages[0];

        using RoleContext observing = new(Role.Observer, RoleAssignment.ProcessCaller());
        using RoleContext unproved = new(Role.Operator, null);
        using RoleContext operating = new(Role.Operator, RoleAssignment.ProcessCaller());
        ObjectActed observed = new GatedOperator(inner, observing, audit)
            .Act(Replay, [kept], Claimed, caller: null)[0];
        ObjectActed unproven = new GatedOperator(inner, unproved, audit)
            .Act(Replay, [kept], Claimed, caller: null)[0];

        Assert.All([observed, unproven], refused =>
        {
            Assert.False(refused.Applied);
            Assert.StartsWith("REFUSED. ", refused.Said, StringComparison.Ordinal);
        });

        // Admitted, the act reaches the surface beneath the gate - a
        // snapshot, which declines it in its own words - as the proven
        // caller, audited so.
        ObjectActed taken = new GatedOperator(inner, operating, audit)
            .Act(Replay, [kept], Claimed, caller: null)[0];

        Assert.Equal(SnapshotOperator.NotActed, taken.Said);
        IReadOnlyList<AuditEntry> audited = audit
            .Read(new AuditQuery { Order = "ascending" }).Records;
        Assert.Contains(audited, record => record.Message?.StartsWith(
            $"{s_me} asked to replay", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(audited, record => record.Message?.Contains(
            Claimed, StringComparison.Ordinal) == true
            || record.Properties.Values.Contains(Claimed));
    }

    public void Dispose()
    {
        _scratch.Dispose();
    }

    private static string Id(XmipDeadMessageRecord entry)
    {
        return entry.Message;
    }

    // Two entries on the receiving node and one on the work processing node; the
    // second declined twice, the first once, the third not asked.
    private SnapshotOperator Over()
    {
        string file = _scratch.Inside($"snapshot-{Guid.NewGuid():N}.xmip");
        File.WriteAllText(
            file,
            $"node = \"{s_cluster.Scope}\"\n"
            + Entry(s_receiver, "m-1", 1, 1_000, "validation = [[\"schema\", \"valid\"]]\n"
                + "declines = [[\"structured\", \"no MessageType\"]]\n")
            + Entry(s_receiver, "m-2", 2, 2_000,
                "validation = [[\"schema\", \"valid\"], [\"signature\", \"valid\"]]\n"
                + "promoted = [[\"MessageType\", \"Invoice\"]]\n"
                + "declines = [[\"structured\", \"MessageType is Invoice, not json\"], "
                + "[\"edi\", \"paused\"]]\n")
            + Entry(s_processor, "m-3", 1, 3_000, string.Empty));

        return new SnapshotOperator(file);
    }

    private static string Entry(string node, string message, int sequence, long millis, string rest)
    {
        return $"[[dead_messages]]\nnode = \"{s_cluster.Scope}/node/{node}\"\n"
            + $"message = \"{message}\"\nsequence = {sequence}\nlocation = \"orders\"\n"
            + $"received_unix_nanos = {millis * 1_000_000}\n{rest}";
    }
}
