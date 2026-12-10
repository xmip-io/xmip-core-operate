using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 14 of <c>include/xmip_operate.h</c>, crossed by P/Invoke
/// (ADR-0013, amendment 2026-09-30): the Subscriptions of every node running
/// in this process. The standing and the hold are the runtime's; this binds
/// the call once and decides none of it. A pause or resume is asked at a
/// node's door through <see cref="RemoteNode.Act"/> and Xmip Storage
/// (ADR-0014, amendment 2026-11-13); there is no remove: a Subscription is
/// added and removed in the TOML configuration.
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed class RuntimeSubscriptions
{
    // A list is this long or less, nearly always.
    private const int Listing = 16 * 1024;

    internal RuntimeSubscriptions()
    {
    }

    /// <summary>The symbols this binds, each of which a runtime must export;
    /// the publication's list is <see cref="PublicationReader"/>'s.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.SubscriptionsEntrypoint,
    ];

    /// <summary>Every Subscription of every node running in this process at
    /// or beneath <paramref name="node"/>; empty for every one.</summary>
    public SubscriptionList Standing(string node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return NativeAnswer.Ask(
            node,
            Listing,
            static (scope, into, out length) =>
                RuntimeExports.Subscriptions(scope, into, (nuint)into.Length, out length),
            static (_, status, json) => status == XmipStatus.Ok
                ? SubscriptionList.Parse(json)
                : throw new InvalidOperationException(
                    $"the runtime answered the Subscriptions with {status}"));
    }
}
