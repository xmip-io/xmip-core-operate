using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

// An action on the objects a surface lists, whatever view found them: the
// type's, never the view's (ADR-0052, amendment 2026-12-09). One preview and
// one act for every type, so no view keeps an act of its own.
public partial interface IOperatorSurface
{
    /// <summary>
    /// Why this surface declines every act asked of it, in its own words — a
    /// snapshot's, which is never acted on — or empty where an act is asked
    /// at a node's door, which decides (<c>OperatorSurface::declines</c>,
    /// section 28.2's standing). What a surface reads to offer no act it
    /// would only decline, never its kind or its name. The default declines,
    /// as <see cref="Act"/>'s does: this surface reaches no node.
    /// </summary>
    public string Declines => $"{Source} reaches no node, so takes no act";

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
        (ObjectType Type, ActionDeclared Action)? declared =
            RuntimeLibrary.Rules.Actions.Declared(action);
        string type = declared?.Type.Name ?? string.Empty;
        string name = declared?.Action.Name ?? string.Empty;

        return [.. objects.Select(one => new ObjectActed(
            one.Node, one.Target, type, name, Acted.Refused,
            $"{Source} takes no action on {type}"))];
    }
}
