using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>The debugger asked of the node a listener reaches.</summary>
public abstract partial class ListenerOperator
{
    /// <inheritdoc />
    public bool TryDebugger(
        string node,
        HeldCaller? caller,
        [NotNullWhen(true)] out DebuggerState? state,
        [NotNullWhen(false)] out string? refusal)
    {
        return _held.Node.TryDebugger(caller, node, out state, out refusal);
    }

    /// <inheritdoc />
    public bool TrySetBreakpoint(
        BreakpointAsked breakpoint,
        HeldCaller? caller,
        [NotNullWhen(true)] out string? id,
        out string said,
        out bool uncertain)
    {
        return _held.Node.TrySetBreakpoint(caller, breakpoint, out id, out said, out uncertain);
    }

    /// <inheritdoc />
    public bool TryPausedJourney(
        XmipPausedJourneyRecord journey,
        (int Section, uint Page) at,
        HeldCaller? caller,
        [NotNullWhen(true)] out XmipOpenedJourney? opened,
        [NotNullWhen(false)] out string? refusal)
    {
        return _held.Node.TryPausedJourney(caller, journey, at, out opened, out refusal);
    }
}
