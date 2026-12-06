using Xmip.Abi.Module;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The Event subscriptions as every surface lists and acts on them (ADR-0065,
/// amendment 2026-09-29): a snapshot lists what its publication carries and
/// declines every act (ADR-0014, amendment 2026-11-13); the one query
/// drills, filters and sorts; every act the runtime knows is a word it takes.
/// </summary>
public sealed class EventSubscriptionSurfaceTest
{
    private static readonly TestCluster Cluster = TestCluster.Read();

    // The test cluster's receiving and sending nodes, by what each declares.
    private static readonly string Receiver = Cluster.WithRole("receiving");
    private static readonly string Sender = Cluster.WithRole("sending");
    private static readonly string Sending = $"{Cluster.Scope}/node/{Sender}";

    private static string Published()
    {
        return $"node = \"{Cluster.Scope}\"\n"
            + Entry(Receiver, 1, "every Event", "active", 3, $"{Cluster.Scope}/node/{Receiver}")
            + Entry(Sender, 2, "every Event ending failure", "paused", 9, Sending)
            + Entry(Sender, 4, "se.xmip.send.failure", "active", 1, Cluster.Scope);
    }

    private static string Entry(
        string node, int id, string action, string state, int queued, string scope)
    {
        return $"[[event_subscriptions]]\nnode = \"{Cluster.Scope}/node/{node}\"\nid = {id}\n"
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
        SnapshotOperator surface = Over(folder, Published());

        EventSubscriptionList listed = surface.EventSubscriptions();
        Assert.Equal(3, listed.EventSubscriptions.Count);
        EventSubscriptionRecord held = listed.EventSubscriptions.Single(entry => entry.Id == 2);
        Assert.True(held.Paused);

        foreach (EventSubscriptionAct act in Enum.GetValues<EventSubscriptionAct>())
        {
            EventSubscriptionOperation declined = surface.Act(held, act, "alice", caller: null);
            Assert.False(declined.Applied);
            Assert.Equal(SnapshotOperator.NotActed, declined.Result);
        }
    }

    [Fact]
    public void TheQueryDrillsFiltersAndSorts()
    {
        using TestFolder folder = new("subscriptions");
        SnapshotOperator surface = Over(folder, Published());

        IReadOnlyList<EventSubscriptionRecord> all =
            surface.EventSubscriptions().EventSubscriptions;

        // Who a subscriber is: its declared name, its identifier where
        // it was declared with none; the default order is by it.
        Assert.Equal(
            ["operations", "on-call", "0199a0a0-0000-7000-8000-000000000004"],
            all.OrderBy(s => s.Id).Select(EventSubscriptionQuery.Who));
        Assert.Equal(
            [4ul, 2ul, 1ul], new EventSubscriptionQuery().Apply(all).Select(s => s.Id));
        Assert.Equal(
            [4ul, 2ul],
            new EventSubscriptionQuery { Location = Sending }.Apply(all)
                .Select(s => s.Id));
        Assert.Equal(
            [4ul],
            new EventSubscriptionQuery { Location = Sending, Id = 4 }.Apply(all)
                .Select(s => s.Id));
        Assert.Equal(
            [2ul, 1ul, 4ul],
            new EventSubscriptionQuery { Sort = "queued", Order = "descending" }.Apply(all)
                .Select(s => s.Id));
        Assert.Equal(
            [1ul],
            new EventSubscriptionQuery { Pattern = $"*/{Receiver}" }.Apply(all)
                .Select(s => s.Id));
        Assert.Equal(Cluster.Name, EventSubscriptionQuery.Cluster(all[0]));
        Assert.Equal(Receiver, EventSubscriptionQuery.NodeName(all[0]));

        ArgumentException refused = Assert.Throws<ArgumentException>(
            () => new EventSubscriptionQuery { Sort = "mood" }.Apply(all));
        Assert.StartsWith("REFUSED", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryActIsAWordTheRuntimeTakes()
    {
        foreach (EventSubscriptionAct act in Enum.GetValues<EventSubscriptionAct>())
        {
            XmipStatus status = RuntimeLibrary.Rules.EventSubscriptions.Act(
                ulong.MaxValue, EventSubscriptionOperation.Word(act), "alice", out string said);

            Assert.True(status == XmipStatus.NotFound, $"{act}: {status} {said}");
        }
    }
}
