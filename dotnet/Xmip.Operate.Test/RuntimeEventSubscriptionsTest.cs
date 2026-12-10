namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeEventSubscriptions"/> crosses section 11's operator calls to
/// the runtime this estate built and back (ADR-0065, amendment 2026-09-29):
/// a subscription refused in this process is never listed, an act on one
/// the hub does not hold is refused in words, and a publication's Event
/// subscriptions are read. No node serves in a test's process, so no
/// subscription is made here (ADR-0019, amendment 2026-11-11); listing,
/// pausing, resuming and removing one the hub holds are proven where a node
/// serves, in the runtime's own tests.
/// </summary>
public sealed class RuntimeEventSubscriptionsTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's receiving and sending nodes, by what each declares.
    private static readonly string s_node =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("receiving")}";
    private static readonly string s_sending =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("sending")}";

    private static RuntimeRules Rules => RuntimeRulesTest.Rules;

    [Fact]
    public void ARefusedSubscriptionIsNeverListedAndAnActOnNoneIsRefused()
    {
        using Audited audited = new();

        Assert.Throws<UnauthorizedAccessException>(() => RuntimeRulesTest.Events.Subscribe(
            "Xmip.Operate.Test", audited.Directory, new EventFilter { Scope = audited.Scope }));

        Assert.DoesNotContain(
            RuntimeRulesTest.EventSubscriptions.Standing(s_node).EventSubscriptions,
            entry => entry.Scope == audited.Scope);
        uint pause = Rules.Actions.Named(ObjectTypeNumber.EventSubscription, "pause")!.Id;
        Assert.False(RuntimeRulesTest.EventSubscriptions.TryAct(
            ulong.MaxValue, pause, "alice", out _, out string? refusal));
        Assert.StartsWith("REFUSED", refusal, StringComparison.Ordinal);

        // An action of another type is no action of an Event subscription's.
        uint replay = Rules.Actions.Named(ObjectTypeNumber.Message, "replay")!.Id;
        Assert.False(RuntimeRulesTest.EventSubscriptions.TryAct(
            ulong.MaxValue, replay, "alice", out _, out refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void APublicationsEventSubscriptionsAreRead()
    {
        string text =
            $"node = \"{s_cluster.Scope}\"\n"
            + $"[[event_subscriptions]]\nnode = \"{s_sending}\"\nid = 2\n"
            + "subscriber = \"operations\"\nparty = \"0199a0a0-0000-7000-8000-000000000001\"\n"
            + "action = \"every Event\"\nstate = \"paused\"\nqueued = 5\n";

        Publication read = RuntimeRulesTest.Published(text);
        EventSubscriptionRecord held = Assert.Single(read.EventSubscriptions.EventSubscriptions);

        Assert.Equal((s_sending, 2ul, true, 5ul), (held.Node, held.Id, held.Paused, held.Queued));
        Assert.Equal(
            ("operations", "0199a0a0-0000-7000-8000-000000000001"), (held.Subscriber, held.Party));
    }
}
