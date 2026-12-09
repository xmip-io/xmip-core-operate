using Xmip.Operate;

namespace Xmip.Surface;

// An action on the objects a surface lists, whatever view found them: the
// type's, never the view's (ADR-0052, amendment 2026-12-09). One preview and
// one act for every type, so no view keeps an act of its own.
public partial interface IOperatorSurface
{
    /// <summary>
    /// What an operator sees before confirming <paramref name="action"/> on
    /// <paramref name="objects"/>: per object whether it applies and why
    /// not, and the one sentence a confirmation asks. Pure, the runtime's
    /// (<c>xmip_action_preview_v1</c>).
    /// </summary>
    public ActionPreview Preview(uint action, IReadOnlyList<IActionable> objects)
    {
        return RuntimeLibrary.Rules.Actions.Preview(action, objects);
    }

    /// <summary>
    /// Take <paramref name="action"/> on <paramref name="objects"/>, by
    /// <paramref name="who"/>, each node asked once with every object of
    /// its own: what came of each, in their order. Each carries the state
    /// it was found in, and the node that owns it refuses it where it is no
    /// longer so, nothing done. Who may act is decided by role (ADR-0009),
    /// by <see cref="GatedOperator"/> here and again by the node. The
    /// default declines every object: this surface reaches no node.
    /// </summary>
    public IReadOnlyList<ObjectActed> Act(
        uint action, IReadOnlyList<IActionable> objects, string who, HeldCaller? caller)
    {
        ArgumentNullException.ThrowIfNull(objects);
        string type = RuntimeLibrary.Rules.Actions.Declared(action)?.Type.Name ?? string.Empty;
        string name = RuntimeLibrary.Rules.Actions.Declared(action)?.Action.Name ?? string.Empty;

        return [.. objects.Select(one => new ObjectActed(
            one.Node, one.Target, type, name, ActOutcome.Refused,
            $"{Source} takes no action on {type}"))];
    }
}
