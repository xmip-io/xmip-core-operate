namespace Xmip.Operate;

/// <summary>
/// One Message that failed, waiting in its Send Port's queue for an
/// operator's Resume or Dismiss of its Journey (runtime-model.md section 13):
/// <c>observe::FailedMessage</c>, read from the JSON section 16 writes.
/// </summary>
/// <param name="Node">The node that sends its Send Port:
/// <c>xmip:///&lt;cluster&gt;/node/&lt;name&gt;</c>.</param>
/// <param name="SendPort">The Send Port it waits at, by name.</param>
/// <param name="Journey">The Journey's identifier: what an act names.</param>
/// <param name="Sequence">Its place in the queue, oldest lowest.</param>
/// <param name="Reason">Why it failed, in words.</param>
public sealed record XmipFailedMessageRecord(
    string Node, string SendPort, string Journey, ulong Sequence, string Reason) : IActionable
{
    /// <summary>Its Journey: <see cref="ObjectTypeNumber.Journey"/>, whose
    /// actions Resume and Dismiss apply to it.</summary>
    public ushort TypeNumber => ObjectTypeNumber.Journey;

    /// <summary>The Journey's identifier.</summary>
    public string Target => Journey;

    /// <summary>Failed, as it waits.</summary>
    public string State => ObjectState.Failed;
}

/// <summary>
/// The Messages that failed at one node's Send Port:
/// <c>observe::FailedMessages</c>.
/// </summary>
/// <param name="Node">The node that sends the Port.</param>
/// <param name="SendPort">The Send Port, by name.</param>
/// <param name="Count">How many failed Messages wait in its queue, as Xmip
/// Storage counts them.</param>
/// <param name="Next">The place in the Port's index of failed Messages the
/// next page reads from, or null where the index was read to its end or the
/// list is a publication's, which carries only its node's window.</param>
/// <param name="Messages">Those listed, oldest first.</param>
/// <param name="Blocked">Whether one of them blocks its sequence now: its
/// Send Port, or a Send Location it may leave by, names a Correlation
/// whose <c>on_failure</c> is <c>block</c>, so every Message of its key waits
/// behind it until an operator resumes or dismisses it.</param>
public sealed record XmipFailedMessagePort(
    string Node,
    string SendPort,
    ulong Count,
    ulong? Next,
    IReadOnlyList<XmipFailedMessageRecord> Messages,
    bool Blocked = false);

/// <summary>
/// The Messages that failed at the Send Ports a node or a publication
/// carries.
/// </summary>
/// <param name="Ports">Each Send Port's, by node and Port.</param>
/// <param name="Listed">Whether the list is an answer: true where a node or
/// a publication was read, even with no Message in it; false where the
/// surface could not list failed Messages at all, or asked and was not
/// answered, so that its emptiness says nothing of the queue.</param>
/// <param name="Failure">Where the surface asked and was not answered — Xmip
/// Storage did not answer the node — what it was told, as one sentence that
/// opens <c>FAILED:</c>; empty otherwise, <see cref="Unlisted"/> among
/// them.</param>
public sealed record XmipFailedMessageList(
    IReadOnlyList<XmipFailedMessagePort> Ports,
    bool Listed = true,
    string Failure = "")
{
    /// <summary>No answer: the surface cannot list failed Messages — it
    /// reaches no node, no runtime is loaded, no publication was read.</summary>
    public static XmipFailedMessageList Unlisted { get; } = new([], false);

    /// <summary>No answer, though the surface asked: <paramref name="why"/>,
    /// as what asked was told it.</summary>
    public static XmipFailedMessageList Unanswered(string why)
    {
        return new XmipFailedMessageList([], false, $"FAILED: {why}");
    }

    /// <summary>Every Message listed, Port by Port.</summary>
    public IEnumerable<XmipFailedMessageRecord> Messages => Ports.SelectMany(port => port.Messages);

    /// <summary>The list section 16 wrote.</summary>
    public static XmipFailedMessageList Parse(ReadOnlySpan<byte> json)
    {
        XmipFailedMessagesWire wire = OperateJson.Read(
            json, OperateJson.Default.XmipFailedMessagesWire);

        // A surface's list (section 28.2) says whether it is one, and why
        // not; section 16's is always one.
        return new XmipFailedMessageList(
            [.. wire.FailedMessages.Select(Port)], wire.Listed, OperateJson.Text(wire.Failure));
    }

    /// <summary>The list <paramref name="json"/> holds, as
    /// <see cref="Parse(ReadOnlySpan{byte})"/> reads it.</summary>
    public static XmipFailedMessageList Parse(ReadOnlyMemory<byte> json)
    {
        return Parse(json.Span);
    }

    private static XmipFailedMessagePort Port(FailedPortWire port)
    {
        string node = OperateJson.Text(port.Node);
        string name = OperateJson.Text(port.SendPort);

        return new XmipFailedMessagePort(
            node,
            name,
            port.Count,
            port.Next,
            [.. port.Messages.Select(failed => Record(node, name, failed))],
            port.Blocked);
    }

    /// <summary>A Message that failed at <paramref name="sendPort"/> of
    /// <paramref name="node"/>, as section 16 or 29 writes it.</summary>
    internal static XmipFailedMessageRecord Record(string node, string sendPort, FailedWire failed)
    {
        return new XmipFailedMessageRecord(
            node,
            sendPort,
            OperateJson.Text(failed.Journey),
            failed.Sequence,
            OperateJson.Text(failed.Reason));
    }
}
