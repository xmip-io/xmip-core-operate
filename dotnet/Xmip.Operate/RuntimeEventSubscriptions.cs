using System.Diagnostics.CodeAnalysis;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 11 of <c>include/xmip_operate.h</c>, what an operator lists and
/// does, crossed by P/Invoke (ADR-0065, amendment 2026-09-29): the Event
/// subscriptions this process's hub holds, and the Event subscription type's actions on
/// one of them. The standing, the acts and their audit are
/// <c>xmip-core-event</c>'s; this binds each call once and decides none of
/// it.
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed class RuntimeEventSubscriptions
{
    // A list is this long or less, nearly always; what an act said, a
    // sentence, is cut at it.
    private const int Listing = 16 * 1024;

    internal RuntimeEventSubscriptions()
    {
    }

    /// <summary>The symbols this binds, each of which a runtime must export;
    /// the publication's list is <see cref="PublicationReader"/>'s.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.EventSubscriptionsEntrypoint,
        OperateAbi.EventSubscriptionActEntrypoint,
    ];

    /// <summary>Every Event subscription this process's hub holds, each at
    /// <paramref name="node"/>, the scope this process publishes at.</summary>
    public EventSubscriptionList Standing(string node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return NativeAnswer.Ask(
            node,
            Listing,
            static (scope, into, out length) =>
                RuntimeExports.EventSubscriptions(scope, into, (nuint)into.Length, out length),
            static (_, status, json) => status == XmipStatus.Ok
                ? EventSubscriptionList.Parse(json)
                : throw new InvalidOperationException(
                    $"the runtime answered the Event subscriptions with {status}"));
    }

    /// <summary>
    /// Take <paramref name="action"/> — one of the Event subscription type's
    /// by its typed identifier (section 30): Pause, Resume or Remove — on
    /// subscription <paramref name="id"/> in this process's hub, by
    /// <paramref name="who"/>: what came of it in <paramref name="said"/>; or
    /// false with the refusal, no such subscription or no such action, in
    /// <paramref name="refusal"/>.
    /// </summary>
    public bool TryAct(
        ulong id,
        uint action,
        string who,
        [NotNullWhen(true)] out string? said,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(who);

        XmipStatus status = NativeOnce.Ask(
            (Id: id, Action: action, Who: who),
            Listing,
            static (state, into, out length) => RuntimeExports.EventSubscriptionAct(
                state.Id, state.Action, state.Who, into, (nuint)into.Length, out length),
            out string answer);

        if (status is not (XmipStatus.Ok or XmipStatus.Invalid or XmipStatus.NotFound))
        {
            throw new InvalidOperationException(
                $"the runtime answered an act on an Event subscription with {status}");
        }

        if (status == XmipStatus.Ok)
        {
            said = answer;
            refusal = null;
            return true;
        }

        said = null;
        refusal = answer;
        return false;
    }
}
