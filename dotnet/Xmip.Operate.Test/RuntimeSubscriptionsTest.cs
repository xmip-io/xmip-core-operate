namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeSubscriptions"/> crosses section 14 to the runtime this
/// estate built and back (ADR-0013, amendment 2026-09-30): no node runs in a
/// test's process, so the list is empty; and a publication's Subscriptions
/// are read. What pausing holds is the runtime's and tested there, and a
/// pause or resume is asked at a node's door (ADR-0014, amendment
/// 2026-11-13); these prove the crossing.
/// </summary>
public sealed class RuntimeSubscriptionsTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's work processing node, by what it declares.
    private static readonly string s_processor = s_cluster.WithRole("work-processing");
    private static readonly string s_node = $"{s_cluster.Scope}/node/{s_processor}";

    [Fact]
    public void NoNodeRunsHereSoNothingIsListed()
    {
        Assert.Empty(RuntimeRulesTest.Subscriptions.Standing(s_node).Subscriptions);
    }

    [Fact]
    public void APublicationsSubscriptionsAreRead()
    {
        string text =
            $"node = \"{s_cluster.Scope}\"\n"
            + $"[[subscriptions]]\nnode = \"{s_node}\"\nname = \"structured\"\n"
            + "application = \"RoundTrip\"\nfilter = 'message.MessageType == \"json\"'\n"
            + "destination = \"the Send Port 'RoundTripOut'\"\nstate = \"paused\"\n"
            + "by = \"alice\"\npicked_up = 7\nheld = 5\n";

        Publication read = RuntimeRulesTest.Published(text);
        SubscriptionRecord held = Assert.Single(read.Subscriptions.Subscriptions);

        Assert.Equal(
            (s_node, "structured", true, 5ul, 7ul),
            (held.Node, held.Name, held.Paused, held.Held, held.PickedUp));
        Assert.Equal(("RoundTrip", "alice"), (held.Application, held.By));
        Assert.Empty(read.EventSubscriptions.EventSubscriptions);
    }

    /// <summary>
    /// ADR-0013 and ADR-0027, amendments 2026-11-11: a Subscription crosses
    /// with the Send Ports its destination reaches, and what the publication
    /// draws crosses with where its work came from and went, every word the
    /// runtime's (<c>xmip_publication_from_to_v1</c>).
    /// </summary>
    [Fact]
    public void ASubscriptionsSendPortsAndADrawnThingsFromAndToCross()
    {
        string location = $"{s_node}/ReceiveLocation/In";
        string text =
            $"node = \"{s_cluster.Scope}\"\n"
            + $"[[records]]\nscope = \"{location}\"\nstate = \"fine\"\n"
            + $"[[subscriptions]]\nnode = \"{s_node}\"\nname = \"onward\"\n"
            + "send_ports = [\"Out\"]\n"
            + "[topology]\nobserved_unix_nanos = 5\n"
            + $"[[topology.nodes]]\nid = \"node/{s_processor}/receive/In\"\nkind = \"endpoint\"\n"
            + $"scope = \"{location}\"\n"
            + $"[[topology.links]]\nid = \"in\"\nfrom = \"node/{s_processor}/receive/In\"\n"
            + $"to = \"node/{s_processor}/process/onward\"\n";

        Publication read = RuntimeRulesTest.Published(text);

        Assert.Equal(["Out"], Assert.Single(read.Subscriptions.Subscriptions).Reaches);
        FromTo path = Assert.Contains(location, read.Topology!.Paths!);
        Assert.Equal($"In [{s_processor}]", path.From);
        Assert.Equal($"Out", path.To);
        Assert.Equal($"from In [{s_processor}] → to Out", path.Line);
        Assert.Equal(
            ["Receive Location", "Subscription", "Send Port"],
            path.Hops.Select(hop => hop.Kind));
        Assert.Equal("no Subscription", path.Unrouted);
    }
}
