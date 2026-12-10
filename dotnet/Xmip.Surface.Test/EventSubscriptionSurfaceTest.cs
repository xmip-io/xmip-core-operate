using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The Event subscriptions as every surface lists and acts on them (ADR-0065,
/// amendment 2026-09-29): a snapshot lists what its publication carries and
/// declines every action (ADR-0014, amendment 2026-11-13); the one query
/// drills, filters and sorts; every action of the type is one the hub takes.
/// </summary>
public sealed class EventSubscriptionSurfaceTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's receiving and sending nodes, by what each declares.
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_sender = s_cluster.WithRole("sending");
    private static readonly string s_sending = $"{s_cluster.Scope}/node/{s_sender}";

    private static string Published()
    {
        return $"node = \"{s_cluster.Scope}\"\n"
            + Entry(
                s_receiver, 1, "every Event", "active", 3, $"{s_cluster.Scope}/node/{s_receiver}")
            + Entry(s_sender, 2, "every Event ending failure", "paused", 9, s_sending)
            + Entry(s_sender, 4, "se.xmip.send.failure", "active", 1, s_cluster.Scope);
    }

    private static string Entry(
        string node, int id, string action, string state, int queued, string scope)
    {
        return $"[[event_subscriptions]]\nnode = \"{s_cluster.Scope}/node/{node}\"\nid = {id}\n"
            + Named(id)
            + $"party = \"0199a0a0-0000-7000-8000-00000000000{id}\"\n"
            + $"action = \"{action}\"\nscope = \"{scope}\"\n"
            + $"state = \"{state}\"\nqueued = {queued}\n";
    }

    // Two declared with a name, as the System Tests' are; the fourth with
    // none, as a program that subscribed by identifier alone is.
    private static string Named(int id)
    {
        return id switch
        {
            1 => "subscriber = \"operations\"\n",
            2 => "subscriber = \"on-call\"\n",
            _ => string.Empty,
        };
    }

    private static SnapshotOperator Over(TestFolder folder, string text)
    {
        string file = folder.Inside("subscriptions.xmip");
        File.WriteAllText(file, text);
        return new SnapshotOperator(file);
    }

    [Fact]
    public void ASnapshotListsWhatItsPublicationCarriesAndDeclinesEveryAct()
    {
        using TestFolder folder = new("subscriptions");
        using SnapshotOperator surface = Over(folder, Published());

        EventSubscriptionList listed = surface.EventSubscriptions();
        Assert.Equal(3, listed.EventSubscriptions.Count);
        EventSubscriptionRecord held = listed.EventSubscriptions.Single(entry => entry.Id == 2);
        Assert.True(held.Paused);

        foreach (ActionDeclared action in Declared().Actions)
        {
            ObjectActed declined = Assert.Single(
                surface.Act(action.Id, [held], "alice", caller: null));
            Assert.False(declined.Applied);
            Assert.Equal(("2", action.Name), (declined.Target, declined.Action));
            Assert.Equal(SnapshotOperator.NotActed, declined.Said);
        }
    }

    [Fact]
    public void TheQueryDrillsFiltersAndSorts()
    {
        using TestFolder folder = new("subscriptions");
        using SnapshotOperator surface = Over(folder, Published());

        IReadOnlyList<EventSubscriptionRecord> all =
            surface.EventSubscriptions().EventSubscriptions;

        // Who a subscriber is: its declared name, its identifier where
        // it was declared with none; the default order is by it.
        Assert.Equal(
            ["operations", "on-call", "0199a0a0-0000-7000-8000-000000000004"],
            all.OrderBy(s => s.Id).Select(EventSubscriptionQuery.Who));
        Assert.Equal(
            [4ul, 2ul, 1ul], Applied(new EventSubscriptionQuery(), all).Select(s => s.Id));
        Assert.Equal(
            [4ul, 2ul],
            Applied(new EventSubscriptionQuery { Location = s_sending }, all)
                .Select(s => s.Id));
        Assert.Equal(
            [4ul],
            Applied(new EventSubscriptionQuery { Location = s_sending, Id = 4 }, all)
                .Select(s => s.Id));
        Assert.Equal(
            [2ul, 1ul, 4ul],
            Applied(new EventSubscriptionQuery { Sort = "queued", Order = "descending" }, all)
                .Select(s => s.Id));
        Assert.Equal(
            [1ul],
            Applied(new EventSubscriptionQuery { Pattern = $"*/{s_receiver}" }, all)
                .Select(s => s.Id));
        Assert.Equal(s_cluster.Name, EventSubscriptionQuery.Cluster(all[0]));
        Assert.Equal(s_receiver, EventSubscriptionQuery.NodeName(all[0]));

        Assert.False(
            new EventSubscriptionQuery { Sort = "mood" }.TryApply(all, out _, out string? refused));
        Assert.StartsWith("REFUSED", refused, StringComparison.Ordinal);
    }

    // What the query chooses of all, asserted to be chosen.
    private static IReadOnlyList<EventSubscriptionRecord> Applied(
        EventSubscriptionQuery query, IReadOnlyList<EventSubscriptionRecord> all)
    {
        Assert.True(
            query.TryApply(all, out IReadOnlyList<EventSubscriptionRecord>? chosen, out string? no),
            no);
        return chosen;
    }

    [Fact]
    public void EveryActionOfTheTypeIsOneTheHubTakes()
    {
        ObjectType type = Declared();
        Assert.Equal(["pause", "resume", "remove"], type.Actions.Select(action => action.Word));

        RuntimeEventSubscriptions hub = RuntimeLibrary.Section(
            static rules => rules.EventSubscriptions, RuntimeEventSubscriptions.Entrypoints);

        foreach (ActionDeclared action in type.Actions)
        {
            Assert.Equal(ActionKind.Act, action.Kind);
            Assert.False(
                hub.TryAct(ulong.MaxValue, action.Id, "alice", out string? said, out _),
                $"{action.Name}: {said}");
        }
    }

    // The Event subscription type as the runtime declares it.
    private static ObjectType Declared()
    {
        return RuntimeLibrary.Rules.Actions.Of(ObjectTypeNumber.EventSubscription)
            ?? throw new InvalidOperationException("the runtime declares no Event subscription");
    }
}
