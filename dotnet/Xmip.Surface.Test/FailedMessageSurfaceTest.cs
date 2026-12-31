using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// The Messages that failed as a surface reading a publication lists them
/// (runtime-model.md section 13; <c>xmip_operate.h</c> section 16): each Send
/// Port's count and its Messages with why, as the publication carries them,
/// drilled to a node or one Port by its scope and paged by place; and where
/// an act on one is left.
/// </summary>
public sealed class FailedMessageSurfaceTest : IDisposable
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's sending node, by what it declares, and another node.
    private static readonly string s_sending =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("sending")}";
    private static readonly string s_receiving =
        $"{s_cluster.Scope}/node/{s_cluster.WithRole("receiving")}";

    private readonly TestFolder _scratch = new("failed");

    public void Dispose()
    {
        _scratch.Dispose();
    }

    private SnapshotOperator Published()
    {
        string orders = _scratch.Inside("orders").Replace('\\', '/');
        string text = $"""
            node = "{s_cluster.Scope}"
            orders = "{orders}"

            [[failed_messages]]
            node = "{s_sending}"
            send_port = "invoices"
            count = 3

            [[failed_messages.messages]]
            journey = "j-1"
            sequence = 2
            reason = "invoices: refused"

            [[failed_messages.messages]]
            journey = "j-2"
            sequence = 5
            reason = "invoices: refused again"

            [[failed_messages]]
            node = "{s_sending}"
            send_port = "orders"
            count = 1

            [[failed_messages.messages]]
            journey = "j-9"
            sequence = 1
            reason = "orders: the share did not answer"

            [[failed_messages]]
            node = "{s_receiving}"
            send_port = "audit"
            count = 1

            [[failed_messages.messages]]
            journey = "j-7"
            sequence = 4
            reason = "audit: refused"
            """;
        string path = _scratch.Inside("snapshot.xmip");
        File.WriteAllText(path, text);

        return new SnapshotOperator(path);
    }

    [Fact]
    public void ThePortsAtOrBeneathAScopeAreListedWithTheirCountAndWhy()
    {
        using SnapshotOperator surface = Published();

        XmipFailedMessageList cluster = surface.FailedMessages(s_cluster.Scope);
        Assert.Equal(3, cluster.Ports.Count);

        XmipFailedMessageList node = surface.FailedMessages(s_sending);
        Assert.Equal(["invoices", "orders"], node.Ports.Select(port => port.SendPort));

        XmipFailedMessagePort port = Assert.Single(
            surface.FailedMessages($"{s_sending}/SendPort/invoices").Ports);
        Assert.Equal((3ul, null), (port.Count, port.Next));
        Assert.Equal(["j-1", "j-2"], port.Messages.Select(journey => journey.Journey));
        XmipFailedMessageRecord first = port.Messages[0];
        Assert.Equal(
            (s_sending, "invoices", 2ul, "invoices: refused"),
            (first.Node, first.SendPort, first.Sequence, first.Reason));
    }

    [Fact]
    public void APageStartsAtItsPlaceAndHoldsAtMostItsCount()
    {
        using SnapshotOperator surface = Published();

        XmipFailedMessagePort paged = Assert.Single(
            surface.FailedMessages($"{s_sending}/SendPort/invoices", from: 3, most: 1).Ports);

        Assert.Equal(["j-2"], paged.Messages.Select(journey => journey.Journey));
        Assert.Equal(3ul, paged.Count);
    }

    [Fact]
    public void APublicationAnswersEvenWhereItListsNoneAndNoPublicationIsNoAnswer()
    {
        using SnapshotOperator surface = Published();

        XmipFailedMessageList none = surface.FailedMessages($"{s_sending}/SendPort/nothing");
        Assert.True(none.Listed);
        Assert.Empty(none.Messages);

        using SnapshotOperator unpublished = new(_scratch.Inside("not-published-yet.xmip"));
        XmipFailedMessageList unread = unpublished.FailedMessages(s_cluster.Scope);
        Assert.False(unread.Listed);
        Assert.False(XmipFailedMessageList.Unlisted.Listed);
    }

    [Fact]
    public void StorageThatDoesNotAnswerIsSaidAsAFailureNotThrownAndNotUnlisted()
    {
        string port = $"{s_sending}/SendPort/invoices";

        XmipFailedMessageList failed = FailedMessageReader.Read(
            port, () => throw new InvalidOperationException("Xmip Storage is not open"));

        Assert.False(failed.Listed);
        Assert.Empty(failed.Messages);
        Assert.NotSame(XmipFailedMessageList.Unlisted, failed);
        Assert.Equal(
            $"FAILED: the Messages that failed at {port} could not be read: "
                + "Xmip Storage is not open",
            failed.Failure);
        Assert.Empty(XmipFailedMessageList.Unlisted.Failure);

        using SnapshotOperator surface = Published();
        XmipFailedMessageList answered =
            FailedMessageReader.Read(port, () => surface.FailedMessages(port));
        Assert.True(answered.Listed);
        Assert.Empty(answered.Failure);

        // Said in one sentence on every surface: none for an answer.
        Assert.Empty(FailedMessageReader.Unlisted(answered, port, surface.Source));
        Assert.Equal(failed.Failure, FailedMessageReader.Unlisted(failed, port, "here"));
        Assert.StartsWith(
            "NOT LISTED: here cannot list",
            FailedMessageReader.Unlisted(XmipFailedMessageList.Unlisted, port, "here"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheFailedMessagesInAPortsQueueNowAreReadFromItsEvidence()
    {
        Assert.Equal(
            2ul,
            FailedMessageReader.FailingIn(
                "sent 4, failed 3, waiting 0, failed in its queue 2; the Message of the "
                + "Journey j-1 failed: x"));
        Assert.Equal(
            0ul,
            FailedMessageReader.FailingIn(
                "sent 4, failed 3, waiting 0, failed in its queue 0; the Message of the "
                + "Journey j-1 failed: x"));
        Assert.Null(FailedMessageReader.FailingIn("sent 4, failed 3, waiting 0"));
        Assert.Null(FailedMessageReader.FailingIn(null));
    }

    [Fact]
    public void AScopeNamesItsNodeAndItsSendPort()
    {
        Assert.Equal(
            (s_sending, "invoices"), FailedMessageReader.PortAt($"{s_sending}/SendPort/invoices"));
        Assert.Equal(
            (s_sending, "Big invoices"),
            FailedMessageReader.PortAt($"{s_sending}/SendPort/Big%20invoices/SendLocation/tcp"));
        Assert.Equal(
            (s_sending, string.Empty), FailedMessageReader.PortAt($"{s_sending}/SendLocation/x"));
        Assert.Equal((s_sending, string.Empty), FailedMessageReader.PortAt(s_sending));
        Assert.Equal((string.Empty, string.Empty), FailedMessageReader.PortAt(s_cluster.Scope));
    }
}
