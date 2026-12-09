using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The Subscriptions as every surface lists and acts on them (ADR-0013,
/// amendment 2026-09-30): a snapshot lists what its publication carries and
/// declines every action, which is asked at a node's door (ADR-0014,
/// amendment 2026-11-13); the one query drills, filters and sorts; the
/// Subscription type acts by Pause and Resume, and never by a remove.
/// </summary>
public sealed class SubscriptionSurfaceTest
{
    private static readonly TestCluster Cluster = TestCluster.Read();

    // The test cluster's work processing and sending nodes, by what each declares.
    private static readonly string Processor = Cluster.WithRole("work-processing");
    private static readonly string Sender = Cluster.WithRole("sending");
    private static readonly string Processing = $"{Cluster.Scope}/node/{Processor}";

    private static string Published()
    {
        return $"node = \"{Cluster.Scope}\"\n"
            + Entry(Processor, "structured", "active", 12, 0)
            + Entry(Processor, "edi", "paused", 3, 9)
            + Entry(Sender, "flat", "active", 40, 0);
    }

    private static string Entry(string node, string name, string state, int picked, int held)
    {
        return $"[[subscriptions]]\nnode = \"{Cluster.Scope}/node/{node}\"\nname = \"{name}\"\n"
            + "application = \"RoundTrip\"\n"
            + $"filter = \"MessageType = '{name}'\"\n"
            + "destination = \"the Send Port 'RoundTripOut'\"\n"
            + $"state = \"{state}\"\npicked_up = {picked}\nheld = {held}\n";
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

        SubscriptionList listed = surface.Subscriptions();
        Assert.Equal(3, listed.Subscriptions.Count);
        SubscriptionRecord held = listed.Subscriptions.Single(entry => entry.Name == "edi");
        Assert.True(held.Paused);
        Assert.Equal(9ul, held.Held);

        foreach (ActionDeclared action in
            Declared().Actions.Where(one => one.Kind == ActionKind.Act))
        {
            ObjectActed declined = Assert.Single(
                surface.Act(action.Id, [held], "alice", caller: null));
            Assert.False(declined.Applied);
            Assert.Equal(ActOutcome.Refused, declined.Outcome);
            Assert.Equal(("Subscription", action.Name), (declined.Type, declined.Action));
            Assert.Equal(SnapshotOperator.NotActed, declined.Said);
        }
    }

    [Fact]
    public void TheQueryDrillsFiltersAndSorts()
    {
        using TestFolder folder = new("subscriptions");
        SnapshotOperator surface = Over(folder, Published());

        IReadOnlyList<SubscriptionRecord> all = surface.Subscriptions().Subscriptions;

        Assert.Equal(
            ["edi", "flat", "structured"],
            new SubscriptionQuery().Apply(all).Select(s => s.Name));
        Assert.Equal(
            ["edi", "structured"],
            new SubscriptionQuery { Location = Processing }.Apply(all)
                .Select(s => s.Name));
        Assert.Equal(
            ["structured"],
            new SubscriptionQuery { Location = Processing, Name = "structured" }
                .Apply(all).Select(s => s.Name));
        // Two hold none: the tie stands in node, then name, order, whatever
        // the nodes are called.
        string[] tied =
        [
            .. new[] { (Node: Processor, Name: "structured"), (Node: Sender, Name: "flat") }
                .OrderBy(one => one.Node, StringComparer.Ordinal)
                .Select(one => one.Name),
        ];
        Assert.Equal(
            ["edi", .. tied],
            new SubscriptionQuery { Sort = "held", Order = "descending" }.Apply(all)
                .Select(s => s.Name));
        Assert.Equal(
            ["flat", "structured", "edi"],
            new SubscriptionQuery { Sort = "picked-up", Order = "descending" }.Apply(all)
                .Select(s => s.Name));
        Assert.Equal(
            ["flat"],
            new SubscriptionQuery { Pattern = $"*/{Sender}" }.Apply(all).Select(s => s.Name));
        Assert.Equal(
            ["edi"],
            new SubscriptionQuery { Pattern = "*/subscription/ed?" }.Apply(all)
                .Select(s => s.Name));
        Assert.Equal(Cluster.Name, SubscriptionQuery.Cluster(all[0]));
        Assert.Equal(Processor, SubscriptionQuery.NodeName(all[0]));

        ArgumentException refused = Assert.Throws<ArgumentException>(
            () => new SubscriptionQuery { Sort = "mood" }.Apply(all));
        Assert.StartsWith("REFUSED", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTypeActsByPauseAndResumeAndNeverRemoves()
    {
        ObjectType type = Declared();
        Assert.Equal(
            [("pause", ActionKind.Act), ("resume", ActionKind.Act)],
            type.Actions.Where(action => action.Kind == ActionKind.Act)
                .Select(action => (action.Word, action.Kind)));
        Assert.DoesNotContain(
            type.Actions, action => action.Kind == ActionKind.Act && action.Word == "remove");
        Assert.StartsWith("A Subscription is added and removed", SubscriptionRecord.Configured,
            StringComparison.Ordinal);
    }

    // The Subscription type as the runtime declares it.
    private static ObjectType Declared()
    {
        return RuntimeLibrary.Rules.Actions.Of(ObjectTypeNumber.Subscription)
            ?? throw new InvalidOperationException("the runtime declares no Subscription");
    }
}
