using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 29 of <c>include/xmip_operate.h</c>, crossed by P/Invoke
/// (runtime-model.md section 22; ADR-0066, amendment 2026-11-25): the
/// Instances of each Work Process of the nodes running in this process, read
/// from the Ledger, and the Messages that failed in its queue. The Instance
/// is the runtime's; this binds the call once and decides none of it. A
/// Message that failed there is resumed or dismissed as every failed Message
/// is, at a node's door through <see cref="RemoteNode.Act"/> and Xmip
/// Storage.
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed class RuntimeInstances
{
    // A list is this long or less, nearly always.
    private const int Listing = 16 * 1024;

    internal RuntimeInstances()
    {
    }

    /// <summary>The symbols this binds, each of which a runtime must export;
    /// the publication's list is <see cref="PublicationReader"/>'s.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.InstancesEntrypoint,
    ];

    /// <summary>
    /// The Instances of the Work Process <paramref name="workProcess"/>
    /// (empty: every one) of every node running in this process at or beneath
    /// <paramref name="node"/> (empty: every one), newest written first, at
    /// most <paramref name="most"/> of each (0: a hundred), and the Messages
    /// that failed in its queue.
    /// </summary>
    /// <exception cref="InvalidOperationException">Xmip Storage did not
    /// answer, in the runtime's words.</exception>
    public WorkProcessInstanceList Standing(string node, string workProcess, uint most)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(workProcess);

        return NativeAnswer.Ask(
            (Node: node, WorkProcess: workProcess, Most: most),
            Listing,
            static (state, into, out length) => RuntimeExports.Instances(
                state.Node, state.WorkProcess, state.Most, into, (nuint)into.Length, out length),
            static (_, status, json) => status == XmipStatus.Ok
                ? WorkProcessInstanceList.Parse(json)
                : throw new InvalidOperationException(Encoding.UTF8.GetString(json)));
    }
}
