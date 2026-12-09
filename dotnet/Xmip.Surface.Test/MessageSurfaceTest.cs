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
    private static readonly string Me = RoleAssignment.ProcessCaller()?.Name ?? "nobody";

    // The name a caller claims, which no act may carry.
    private const string Claimed = "claimed-by-the-caller";

    // A Journey's identifier as the node publishes it at its Send Port.
    private const string Journey = "01928f6e-7c1a-7d3e-9a4b-5c6d7e8f9a0b";

    private static readonly TestCluster Cluster = TestCluster.Read();

    // The test cluster's sending node, by what it declares, and a Send Port on it.
    private static readonly string Sender = Cluster.WithRole("sending");
    private static readonly string Sending = $"{Cluster.Scope}/node/{Sender}";
    private static readonly string Port = $"{Sending}/SendPort/invoices";

    // The Message of the Journey, failed at the Send Port.
    private static readonly FailedMessageRecord Failed =
        new(Sending, "invoices", Journey, 0, "every Send Location failed its tries");

    private readonly TestFolder scratch = new("journey");

    private string Audit => scratch.Inside("audit");

    [Theory]
    [InlineData("resume")]
    [InlineData("dismiss")]
    public void ASnapshotDeclinesEitherActionOfTheJourney(string word)
    {
        ObjectActed declined = Assert.Single(Over().Act(
            TestActions.Of(ObjectTypeNumber.Journey, word), [Failed], "alice", caller: null));

        Assert.False(declined.Applied);
        Assert.Equal((Sending, Journey), (declined.Node, declined.Target));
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
            (Failed.TypeNumber, Failed.Target, Failed.State));
        Assert.Equal(Sending, ScopeTree.NodeScope(Port));
    }

    [Fact]
    public void APreviewGreysAJourneyThatIsNotFailedAndSaysWhy()
    {
        uint resume = TestActions.Of(ObjectTypeNumber.Journey, "resume");
        ScopeObject running = new(ObjectTypeNumber.Journey, Sending, "j-running", "Running");
        IOperatorSurface surface = Over();

        ActionPreview preview = surface.Preview(resume, [Failed, running]);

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
    public void TheGateRefusesAnObserverAndAnUnprovenCallerAndTakesAnOperatorAsProven()
    {
        ProgramAudit audit = new("Xmip.Surface.Test", Audit);
        SnapshotOperator inner = Over();
        uint resume = TestActions.Of(ObjectTypeNumber.Journey, "resume");
        uint dismiss = TestActions.Of(ObjectTypeNumber.Journey, "dismiss");

        ObjectActed observed = Assert.Single(new GatedOperator(
                inner, new RoleContext(Role.Observer, RoleAssignment.ProcessCaller()), audit)
            .Act(resume, [Failed], Claimed, caller: null));
        ObjectActed unproven = Assert.Single(new GatedOperator(
                inner, new RoleContext(Role.Operator, null), audit)
            .Act(dismiss, [Failed], Claimed, caller: null));

        Assert.All([observed, unproven], refused =>
        {
            Assert.Equal(ActOutcome.Refused, refused.Outcome);
            Assert.Equal(("Journey", Journey), (refused.Type, refused.Target));
            Assert.StartsWith("REFUSED. ", refused.Said, StringComparison.Ordinal);
        });

        // Every role sees every action: an Observer is shown the preview.
        IOperatorSurface seen = new GatedOperator(
            inner, new RoleContext(Role.Observer, RoleAssignment.ProcessCaller()), audit);
        Assert.Equal(1, seen.Preview(resume, [Failed]).Acts);

        // Admitted, the action reaches the surface beneath the gate - a
        // snapshot, which declines it in its own words - as the proven
        // caller, audited so.
        ObjectActed taken = Assert.Single(new GatedOperator(
                inner, new RoleContext(Role.Operator, RoleAssignment.ProcessCaller()), audit)
            .Act(resume, [Failed], Claimed, caller: null));

        Assert.Equal(SnapshotOperator.NotActed, taken.Said);
        IReadOnlyList<AuditEntry> audited = audit
            .Read(new AuditQuery { Order = "ascending" }).Records;
        Assert.Contains(audited, record => record.Message?.StartsWith(
            $"{Me} asked to resume", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(audited, record => record.Message?.Contains(
            Claimed, StringComparison.Ordinal) == true
            || record.Properties.Values.Contains(Claimed));
    }

    [Fact]
    public void TheGateDecidesAndAuditsEachObjectAndKeepsTheirOrder()
    {
        ProgramAudit audit = new("Xmip.Surface.Test", Audit);
        FailedMessageRecord second = Failed with { Journey = "j-2", Sequence = 1 };

        IReadOnlyList<ObjectActed> answered = new GatedOperator(
                Over(), new RoleContext(Role.Operator, RoleAssignment.ProcessCaller()), audit)
            .Act(TestActions.Of(ObjectTypeNumber.Journey, "dismiss"), [Failed, second],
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
        scratch.Dispose();
    }

    // A publication of the test cluster.
    private SnapshotOperator Over()
    {
        string file = scratch.Inside($"snapshot-{Guid.NewGuid():N}.xmip");
        File.WriteAllText(file, $"node = \"{Cluster.Scope}\"\n");

        return new SnapshotOperator(file);
    }
}
