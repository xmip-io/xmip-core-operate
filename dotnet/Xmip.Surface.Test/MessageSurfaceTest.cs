using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// Resume and Dismiss on a Message that failed as every surface takes them
/// (runtime-model.md section 13; ADR-0052, amendment 2026-12-09): a failed
/// Message is a Journey, and its actions are that type's, declared once by
/// the runtime, with no Retry among them; a snapshot declines either, which
/// is asked at a node's door (ADR-0014, amendment 2026-11-13); a preview
/// greys an object that is not failed, said why; and an action from
/// elsewhere passes the one role check per object, taken as the proven
/// caller and never the name given (ADR-0009, amendment 2026-10-03).
/// </summary>
public sealed class MessageSurfaceTest : IDisposable
{
    // The caller the runtime proved, this process's account, as it names it.
    private static readonly string s_me = RoleAssignment.ProcessCaller()?.Name ?? "nobody";

    // The name a caller claims, which no act may carry.
    private const string Claimed = "claimed-by-the-caller";

    // A Journey's identifier as the node publishes it at its Send Port.
    private const string Journey = "01928f6e-7c1a-7d3e-9a4b-5c6d7e8f9a0b";

    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's sending node, by what it declares, and a Send Port on it.
    private static readonly string s_sender = s_cluster.WithRole("sending");
    private static readonly string s_sending = $"{s_cluster.Scope}/node/{s_sender}";
    private static readonly string s_port = $"{s_sending}/SendPort/invoices";

    // The Message of the Journey, failed at the Send Port.
    private static readonly XmipFailedMessageRecord s_failed =
        new(s_sending, "invoices", Journey, 0, "every Send Location failed its tries");

    private readonly TestFolder _scratch = new("journey");

    private string Audit => _scratch.Inside("audit");

    [Theory]
    [InlineData("resume")]
    [InlineData("dismiss")]
    public void ASnapshotDeclinesEitherActionOfTheJourney(string word)
    {
        using SnapshotOperator surface = Over();
        ObjectActed declined = Assert.Single(surface.Act(
            TestActions.Of(ObjectTypeNumber.Journey, word), [s_failed], "alice", caller: null));

        Assert.False(declined.Applied);
        Assert.Equal((s_sending, Journey), (declined.Node, declined.Target));
        Assert.Equal("Journey", declined.Type);
        Assert.Equal(SnapshotOperator.NotActed, declined.Said);
    }

    [Fact]
    public void ResumeAndDismissAreTheJourneysActionsAndNoneRetries()
    {
        ObjectType journey = RuntimeLibrary.Rules.Actions.Of(ObjectTypeNumber.Journey)
            ?? throw new InvalidOperationException("the runtime declares no Journey");

        Assert.Equal(
            ["resume", "dismiss"],
            journey.Actions.Where(action => action.Kind == ActionKind.Act)
                .Select(action => action.Word));
        Assert.DoesNotContain(journey.Actions, action => action.Word == "retry");
        Assert.Equal(
            (ObjectTypeNumber.Journey, Journey, ObjectState.Failed),
            (s_failed.TypeNumber, s_failed.Target, s_failed.State));
        Assert.Equal(s_sending, ScopeTree.NodeScope(s_port));
    }

    [Fact]
    public void APreviewGreysAJourneyThatIsNotFailedAndSaysWhy()
    {
        uint resume = TestActions.Of(ObjectTypeNumber.Journey, "resume");
        ScopeObject running = new(ObjectTypeNumber.Journey, s_sending, "j-running", "Running");
        using SnapshotOperator snapshot = Over();
        IOperatorSurface surface = snapshot;

        ActionPreview preview = surface.Preview(resume, [s_failed, running]);

        Assert.Equal((resume, ActionKind.Act, 1), (preview.Action, preview.Kind, preview.Acts));
        Assert.NotEmpty(preview.Asks);
        Assert.Equal([true, false], preview.Objects.Select(one => one.Applies));
        Assert.NotEmpty(preview.Objects[1].Said);
    }

    [Fact]
    public void TheLastMessageThatFailedIsReadFromTheSendPortsEvidence()
    {
        Assert.Equal(
            Journey,
            FailedMessageReader.FailedIn(
                $"started; tcp at 127.0.0.1:9; sent 4, failed 1, waiting 0; the Message of the "
                + $"Journey {Journey} failed: every Send Location failed its tries; the Message "
                + "of the Journey before"));
        Assert.Null(FailedMessageReader.FailedIn("started; sent 4, failed 0, waiting 0"));
        Assert.Null(FailedMessageReader.FailedIn(null));
    }

    [Fact]
    public void ProtectedReadsRequireAProvenGrantBeforeReachingTheSurface()
    {
        ProgramAudit audit = new("Xmip.Surface.Test", Audit);
        using SnapshotOperator inner = Over();
        using RoleContext observer = new(Role.None, RoleAssignment.ProcessCaller());
        using RoleContext missing = new(Role.Operator, null);
        using RoleContext other = new(Role.Operator, RoleAssignment.ProcessCaller());

        foreach (RoleContext context in new[] { observer, missing })
        {
            GatedOperator gate = new(inner, context, audit);
            Assert.False(gate.TrySecrets(
                "node", other.Caller, out IReadOnlyList<SecretRecord>? secrets,
                out string? denied));
            Assert.Null(secrets);
            Assert.StartsWith("REFUSED. ", denied, StringComparison.Ordinal);
            Assert.False(gate.TryAudit(
                new AuditQuery(), other.Caller, out AuditRead? records, out denied));
            Assert.Null(records);
            Assert.StartsWith("REFUSED. ", denied, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheGateRefusesAnObserverAndAnUnprovenCallerAndTakesAnOperatorAsProven()
    {
        ProgramAudit audit = new("Xmip.Surface.Test", Audit);
        using SnapshotOperator inner = Over();
        uint resume = TestActions.Of(ObjectTypeNumber.Journey, "resume");
        uint dismiss = TestActions.Of(ObjectTypeNumber.Journey, "dismiss");

        using RoleContext observing = new(Role.Observer, RoleAssignment.ProcessCaller());
        using RoleContext unproved = new(Role.Operator, null);
        using RoleContext operating = new(Role.Operator, RoleAssignment.ProcessCaller());
        ObjectActed observed = Assert.Single(new GatedOperator(inner, observing, audit)
            .Act(resume, [s_failed], Claimed, caller: null));
        ObjectActed unproven = Assert.Single(new GatedOperator(inner, unproved, audit)
            .Act(dismiss, [s_failed], Claimed, caller: null));

        Assert.All([observed, unproven], refused =>
        {
            Assert.Equal(Acted.Refused, refused.Outcome);
            Assert.Equal(("Journey", Journey), (refused.Type, refused.Target));
            Assert.StartsWith("REFUSED. ", refused.Said, StringComparison.Ordinal);
        });

        // Every role sees every action: an Observer is shown the preview.
        IOperatorSurface seen = new GatedOperator(inner, observing, audit);
        Assert.Equal(1, seen.Preview(resume, [s_failed]).Acts);

        // Admitted, the action reaches the surface beneath the gate - a
        // snapshot, which declines it in its own words - as the proven
        // caller, audited so.
        ObjectActed taken = Assert.Single(new GatedOperator(inner, operating, audit)
            .Act(resume, [s_failed], Claimed, caller: null));

        Assert.Equal(SnapshotOperator.NotActed, taken.Said);
        IReadOnlyList<AuditEntry> audited = audit
            .Read(new AuditQuery { Order = "ascending" }).Records;
        Assert.Contains(audited, record => record.Message?.StartsWith(
            $"{s_me} asked to resume", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(audited, record => record.Message?.Contains(
            Claimed, StringComparison.Ordinal) == true
            || record.Properties.Values.Contains(Claimed));
    }

    [Fact]
    public void TheGateDecidesAndAuditsEachObjectAndKeepsTheirOrder()
    {
        ProgramAudit audit = new("Xmip.Surface.Test", Audit);
        XmipFailedMessageRecord second = s_failed with { Journey = "j-2", Sequence = 1 };

        using SnapshotOperator inner = Over();
        using RoleContext operating = new(Role.Operator, RoleAssignment.ProcessCaller());
        IReadOnlyList<ObjectActed> answered = new GatedOperator(inner, operating, audit)
            .Act(TestActions.Of(ObjectTypeNumber.Journey, "dismiss"), [s_failed, second],
                Claimed, caller: null);

        Assert.Equal([Journey, "j-2"], answered.Select(one => one.Target));
        IReadOnlyList<AuditEntry> audited = audit
            .Read(new AuditQuery { Order = "ascending" }).Records;
        Assert.Contains(audited, record => record.Message?.Contains(
            $"'{Journey}'", StringComparison.Ordinal) == true);
        Assert.Contains(audited, record => record.Message?.Contains(
            "'j-2'", StringComparison.Ordinal) == true);
    }

    public void Dispose()
    {
        _scratch.Dispose();
    }

    // A publication of the test cluster.
    private SnapshotOperator Over()
    {
        string file = _scratch.Inside($"snapshot-{Guid.NewGuid():N}.xmip");
        File.WriteAllText(file, $"node = \"{s_cluster.Scope}\"\n");

        return new SnapshotOperator(file);
    }
}
