using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 16 of <c>include/xmip_operate.h</c>, crossed by P/Invoke
/// (runtime-model.md section 13; ADR-0013): the Messages that failed at the
/// Send Ports of the nodes running in this process, read from Xmip Storage a
/// page at a time. The Message is the runtime's; this binds the call once
/// and decides none of it. Resume and Dismiss, the actions of its Journey,
/// are asked at a node's door
/// through <see cref="RemoteNode.Act"/> and Xmip Storage (ADR-0014,
/// amendment 2026-11-13).
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed class RuntimeMessages
{
    // A list is this long or less, nearly always.
    private const int Listing = 16 * 1024;

    internal RuntimeMessages()
    {
    }

    /// <summary>The symbols this binds, each of which a runtime must
    /// export; the publication's list is <see cref="PublicationReader"/>'s.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.FailedMessagesEntrypoint,
    ];

    /// <summary>
    /// The Messages that failed at the Send Port <paramref name="port"/>
    /// (empty: every one) of every node running in this process at or
    /// beneath <paramref name="node"/> (empty: every one), read from Xmip
    /// Storage from the place <paramref name="from"/> on, at most
    /// <paramref name="most"/> of each Port (0: a hundred).
    /// </summary>
    /// <exception cref="InvalidOperationException">Xmip Storage did not
    /// answer, in the runtime's words.</exception>
    public XmipFailedMessageList Failed(string node, string port, ulong from, uint most)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(port);

        return NativeAnswer.Ask(
            (Node: node, Port: port, From: from, Most: most),
            Listing,
            static (state, into, out length) => RuntimeExports.FailedMessages(
                state.Node,
                state.Port,
                state.From,
                state.Most,
                into,
                (nuint)into.Length,
                out length),
            static (_, status, json) => status == XmipStatus.Ok
                ? XmipFailedMessageList.Parse(json)
                : throw new InvalidOperationException(Encoding.UTF8.GetString(json)));
    }
}
