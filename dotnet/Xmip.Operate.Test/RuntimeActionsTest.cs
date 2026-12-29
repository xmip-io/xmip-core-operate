using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeActions"/> crosses section 30 of <c>xmip_operate.h</c>
/// to the runtime this estate built and back (ADR-0052, amendment
/// 2026-12-09): every type's number is the runtime's, each action's
/// identifier carries its type, each kind reads as the closed
/// <see cref="ActionKind"/>, and a preview greys what an action does not
/// apply to, said why. What the actions do is the runtime's and tested
/// there; these prove the crossing.
/// </summary>
public sealed class RuntimeActionsTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    private static readonly string s_node =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("sending")}";

    private static RuntimeRules Rules => RuntimeRulesTest.Rules;

    [Theory]
    [InlineData(ObjectTypeNumber.Message, "message")]
    [InlineData(ObjectTypeNumber.Journey, "journey")]
    [InlineData(ObjectTypeNumber.Subscription, "subscription")]
    [InlineData(ObjectTypeNumber.EventSubscription, "event-subscription")]
    [InlineData(ObjectTypeNumber.SendPort, "send-port")]
    [InlineData(ObjectTypeNumber.ReceiveLocation, "receive-location")]
    [InlineData(ObjectTypeNumber.Setting, "setting")]
    [InlineData(ObjectTypeNumber.Identity, "identity")]
    [InlineData(ObjectTypeNumber.FirewallCrossing, "firewall-crossing")]
    [InlineData(ObjectTypeNumber.Node, "node")]
    [InlineData(ObjectTypeNumber.Stage, "stage")]
    [InlineData(ObjectTypeNumber.WorkProcess, "work-process")]
    [InlineData(ObjectTypeNumber.Debugger, "debugger")]
    [InlineData(ObjectTypeNumber.Breakpoint, "breakpoint")]
    public void EachTypeNumberIsTheRuntimesAndEachActionCarriesIt(ushort number, string word)
    {
        ObjectType type = Rules.Actions.Of(number)
            ?? throw new InvalidOperationException($"the runtime declares no type {number}");

        Assert.Equal((number, word), (type.Number, type.Word));
        Assert.True(number < OperateAbi.ModuleTypes, $"{word} is Xmip's");

        foreach (ActionDeclared action in type.Actions)
        {
            Assert.Equal(number, OperateAbi.ActionType(action.Id));
            Assert.True(Enum.IsDefined(action.Kind), $"{action.Name}: {action.Kind}");
            (ObjectType Type, ActionDeclared Action) declared =
                Rules.Actions.Declared(action.Id) ?? throw new InvalidOperationException(
                    $"{action.Name} is not found by its identifier");
            Assert.Same(action, declared.Action);
            Assert.Same(action, Rules.Actions.Named(number, action.Word));
        }
    }

    [Theory]
    [InlineData(ObjectTypeNumber.Message, "replay", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Journey, "resume", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Journey, "dismiss", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Subscription, "pause", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Subscription, "resume", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.EventSubscription, "pause", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.EventSubscription, "resume", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.EventSubscription, "remove", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.SendPort, "pause", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.ReceiveLocation, "resume", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Node, "pause", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Stage, "resume", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.WorkProcess, "pause", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Subscription, "debug", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Debugger, "activate", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Debugger, "deactivate", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Breakpoint, "remove", ActionKind.Act)]
    [InlineData(ObjectTypeNumber.Setting, "configure", ActionKind.Configure)]
    [InlineData(ObjectTypeNumber.Identity, "export", ActionKind.NotYetAvailable)]
    public void EachActionIsDeclaredOnItsTypeOfItsKind(ushort type, string word, ActionKind kind)
    {
        ActionDeclared action = Rules.Actions.Named(type, word)
            ?? throw new InvalidOperationException($"the runtime declares no {word} of {type}");

        Assert.Equal(kind, action.Kind);
        Assert.Equal(OperateAbi.ActionId(type, (ushort)(action.Id & 0xFFFF)), action.Id);
        Assert.NotEmpty(action.Name);
        Assert.NotEmpty(action.Says);
    }

    [Fact]
    public void NoTypeRetriesAndAFirewallCrossingIsTheMachineOwners()
    {
        Assert.Null(Rules.Actions.Named(ObjectTypeNumber.Journey, "retry"));
        Assert.Null(Rules.Actions.Of(OperateAbi.ModuleTypes));
        Assert.Null(Rules.Actions.Declared(OperateAbi.ActionId(ObjectTypeNumber.Message, 0xFFFF)));

        ObjectType crossing = Rules.Actions.Of(ObjectTypeNumber.FirewallCrossing)
            ?? throw new InvalidOperationException("the runtime declares no firewall crossing");
        Assert.NotEmpty(crossing.Actions);
        Assert.All(crossing.Actions, action => Assert.Equal(ActionKind.Outside, action.Kind));
    }

    [Fact]
    public void TheStatesTheRecordsCarryAreTheOnesTheirActionsApplyIn()
    {
        ActionPreview replay = Rules.Actions.Preview(
            Rules.Actions.Named(ObjectTypeNumber.Message, "replay")!.Id,
            [new ScopeObject(ObjectTypeNumber.Message, s_node, "m-1", ObjectState.NoJourney)]);
        ActionPreview resume = Rules.Actions.Preview(
            Rules.Actions.Named(ObjectTypeNumber.Journey, "resume")!.Id,
            [new ScopeObject(ObjectTypeNumber.Journey, s_node, "j-1", ObjectState.Failed)]);

        Assert.All([replay, resume], preview =>
        {
            Assert.Equal(1, preview.Acts);
            Assert.True(Assert.Single(preview.Objects).Applies, preview.Objects[0].Said);
        });
        Assert.Equal(("Message", ActionKind.Act), (replay.Type, replay.Kind));
    }

    [Fact]
    public void AnActionThatIsNoActIsGreyedOnEveryObjectInItsOwnWords()
    {
        foreach (ActionDeclared action in Rules.Actions.Types
                     .SelectMany(type => type.Actions)
                     .Where(action => action.Kind != ActionKind.Act))
        {
            ActionPreview preview = Rules.Actions.Preview(
                action.Id,
                [new ScopeObject(OperateAbi.ActionType(action.Id), s_node, "one", string.Empty)]);

            Assert.Equal((action.Kind, 0), (preview.Kind, preview.Acts));
            ObjectPreview one = Assert.Single(preview.Objects);
            Assert.False(one.Applies, action.Name);
            Assert.NotEmpty(one.Said);
        }
    }

    [Fact]
    public void APreviewOfNoDeclaredActionIsRefused()
    {
        ArgumentException refused = Assert.Throws<ArgumentException>(() => Rules.Actions.Preview(
            OperateAbi.ActionId(ObjectTypeNumber.Message, 0xFFFF),
            [new ScopeObject(ObjectTypeNumber.Message, s_node, "m-1", ObjectState.NoJourney)]));
        Assert.NotEmpty(refused.Message);
    }
}
