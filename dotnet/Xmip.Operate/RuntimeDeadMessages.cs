using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 15 of <c>include/xmip_operate.h</c>, crossed by P/Invoke
/// (ADR-0052, amendment 2026-10-01): the Dead Message Queues of every node
/// running in this process. The queue is the runtime's; this binds the call
/// once and decides none of it. A Replay is asked at a node's door through
/// <see cref="RemoteNode.Act"/> and Xmip Storage (ADR-0014, amendment
/// 2026-11-13).
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed class RuntimeDeadMessages
{
    // A list is this long or less, nearly always.
    private const int Listing = 16 * 1024;

    internal RuntimeDeadMessages()
    {
    }

    /// <summary>The symbols this binds, each of which a runtime must export;
    /// the publication's list is <see cref="PublicationReader"/>'s.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.DeadMessagesEntrypoint,
    ];

    /// <summary>What the Dead Message Queue of every node running in this
    /// process at or beneath <paramref name="node"/> keeps; empty for every
    /// one.</summary>
    public XmipDeadMessageList Standing(string node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return NativeAnswer.Ask(
            node,
            Listing,
            static (scope, into, out length) =>
                RuntimeExports.DeadMessages(scope, into, (nuint)into.Length, out length),
            static (_, status, json) => status == XmipStatus.Ok
                ? XmipDeadMessageList.Parse(json)
                : throw new InvalidOperationException(
                    $"the runtime answered the Dead Message Queues with {status}"));
    }
}
