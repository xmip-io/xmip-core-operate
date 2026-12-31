using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

// The debugger of a node's cluster, read through a surface; what acts on it
// is Act, as on every object. The default reaches no node.
public partial interface IOperatorSurface
{
    /// <summary>The debugger of the cluster of <paramref name="node"/>, a
    /// node or a cluster, empty for the node this surface reaches; false with
    /// the node's words in <paramref name="refusal"/>.</summary>
    public bool TryDebugger(
        string node,
        HeldCaller? caller,
        [NotNullWhen(true)] out DebuggerState? state,
        [NotNullWhen(false)] out string? refusal)
    {
        state = null;
        refusal = $"{Source} reaches no node, so has no debugger";
        return false;
    }

    /// <summary>Set <paramref name="breakpoint"/>: true with its identifier;
    /// false where it was refused, or, <paramref name="uncertain"/>, may have
    /// been set; <paramref name="said"/> the node's sentence.</summary>
    public bool TrySetBreakpoint(
        BreakpointAsked breakpoint,
        HeldCaller? caller,
        [NotNullWhen(true)] out string? id,
        out string said,
        out bool uncertain)
    {
        id = null;
        said = $"{Source} reaches no node to set a breakpoint";
        uncertain = false;
        return false;
    }

    /// <summary>The paused Journey <paramref name="journey"/> opened, with
    /// the page of the Section <paramref name="at"/> names; false with why
    /// not in <paramref name="refusal"/>.</summary>
    public bool TryPausedJourney(
        XmipPausedJourneyRecord journey,
        (int Section, uint Page) at,
        HeldCaller? caller,
        [NotNullWhen(true)] out XmipOpenedJourney? opened,
        [NotNullWhen(false)] out string? refusal)
    {
        opened = null;
        refusal = $"{Source} reaches no node, so opens no paused Journey";
        return false;
    }
}
