using Xmip.Abi.Operate;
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
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's work processing and sending nodes, by what each declares.
    private static readonly string s_processor = s_cluster.WithRole("work-processing");
    private static readonly string s_sender = s_cluster.WithRole("sending");
    private static readonly string s_processing = $"{s_cluster.Scope}/node/{s_processor}";

    private static string Published()
    {
        return $"node = \"{s_cluster.Scope}\"\n"
            + Entry(s_processor, "structured", "active", 12, 0)
            + Entry(s_processor, "edi", "paused", 3, 9)
            + Entry(s_sender, "flat", "active", 40, 0);
    }

    private static string Entry(string node, string name, string state, int picked, int held)
    {
        return $"[[subscriptions]]\nnode = \"{s_cluster.Scope}/node/{node}\"\nname = \"{name}\"\n"
            + "application = \"RoundTrip\"\n"
            + $"filter = 'message.MessageType == \"{name}\"'\n"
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
        using SnapshotOperator surface = Over(folder, Published());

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
            Assert.Equal(Acted.Refused, declined.Outcome);
            Assert.Equal(("Subscription", action.Name), (declined.Type, declined.Action));
            Assert.Equal(SnapshotOperator.NotActed, declined.Said);
        }
    }

    [Fact]
    public void TheQueryDrillsFiltersAndSorts()
    {
        using TestFolder folder = new("subscriptions");
        using SnapshotOperator surface = Over(folder, Published());

        IReadOnlyList<SubscriptionRecord> all = surface.Subscriptions().Subscriptions;

        Assert.Equal(
            ["edi", "flat", "structured"],
            Applied(new SubscriptionQuery(), all).Select(s => s.Name));
        Assert.Equal(
            ["edi", "structured"],
            Applied(new SubscriptionQuery { Location = s_processing }, all)
                .Select(s => s.Name));
        Assert.Equal(
            ["structured"],
            Applied(new SubscriptionQuery { Location = s_processing, Name = "structured" }, all)
                .Select(s => s.Name));
        // Two hold none: the tie stands in node, then name, order, whatever
        // the nodes are called.
        string[] tied =
        [
            .. new[] { (Node: s_processor, Name: "structured"), (Node: s_sender, Name: "flat") }
                .OrderBy(one => one.Node, StringComparer.Ordinal)
                .Select(one => one.Name),
        ];
        Assert.Equal(
            ["edi", .. tied],
            Applied(new SubscriptionQuery { Sort = "held", Order = "descending" }, all)
                .Select(s => s.Name));
        Assert.Equal(
            ["flat", "structured", "edi"],
            Applied(new SubscriptionQuery { Sort = "picked-up", Order = "descending" }, all)
                .Select(s => s.Name));
        Assert.Equal(
            ["flat"],
            Applied(new SubscriptionQuery { Pattern = $"*/{s_sender}" }, all).Select(s => s.Name));
        Assert.Equal(
            ["edi"],
            Applied(new SubscriptionQuery { Pattern = "*/subscription/ed?" }, all)
                .Select(s => s.Name));
        Assert.Equal(s_cluster.Name, SubscriptionQuery.Cluster(all[0]));
        Assert.Equal(s_processor, SubscriptionQuery.NodeName(all[0]));

        Assert.False(
            new SubscriptionQuery { Sort = "mood" }.TryApply(all, out _, out string? refused));
        Assert.StartsWith("REFUSED", refused, StringComparison.Ordinal);
    }

    // What the query chooses of all, asserted to be chosen.
    private static IReadOnlyList<SubscriptionRecord> Applied(
        SubscriptionQuery query, IReadOnlyList<SubscriptionRecord> all)
    {
        Assert.True(
            query.TryApply(all, out IReadOnlyList<SubscriptionRecord>? chosen, out string? no), no);
        return chosen;
    }

    [Fact]
    public void TheTypeActsByPauseAndResumeAndNeverRemoves()
    {
        ObjectType type = Declared();
        Assert.Equal(
            [("pause", ActionKind.Act), ("resume", ActionKind.Act), ("debug", ActionKind.Act)],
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
