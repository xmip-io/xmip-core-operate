using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Xmip.Abi.Module;

namespace Xmip.Operate;

// The debugger asked of a node (section 33): each question as a caller,
// answered in the runtime's JSON or refused in its words.
public sealed partial class SurfaceNode
{
    /// <summary>The debugger of the cluster of the node or cluster
    /// <paramref name="node"/>, every page of its paused Journeys; or the
    /// refusal, in words.</summary>
    public bool TryDebugger(
        HeldCaller? caller,
        string node,
        [NotNullWhen(true)] out DebuggerState? state,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(node);

        List<XmipPausedJourneyRecord> paused = [];
        ulong after = 0;

        while (true)
        {
            string asked = JsonSerializer.Serialize(
                new DebuggerAskedWire(node, after), OperateJson.Default.DebuggerAskedWire);

            if (!TryTaken(
                RuntimeExports.SurfaceDebugger, caller?.Handle ?? 0, asked, again: true,
                OperateJson.Default.DebuggerWire, out DebuggerWire? said, out refusal, out _))
            {
                state = null;
                return false;
            }

            paused.AddRange(said.Paused.Select(one => one.Record(said.Node)));

            if (said.Paused.Count == 0 || said.Paused[^1].Place <= after)
            {
                state = new DebuggerState(
                    said.Cluster, said.Node, said.Active, said.By,
                    [.. said.Breakpoints.Select(one => one.Record(said.Node))], paused);
                return true;
            }

            after = said.Paused[^1].Place;
        }
    }

    /// <summary>The breakpoint <paramref name="breakpoint"/> set: its
    /// identifier and the node's sentence; or the refusal, in words, which
    /// says so where it may have been set (<paramref name="uncertain"/>).</summary>
    public bool TrySetBreakpoint(
        HeldCaller? caller,
        BreakpointAsked breakpoint,
        [NotNullWhen(true)] out string? id,
        out string said,
        out bool uncertain)
    {
        ArgumentNullException.ThrowIfNull(breakpoint);

        string asked = JsonSerializer.Serialize(
            breakpoint, OperateJson.Default.BreakpointAsked);
        bool set = TryTaken(
            RuntimeExports.SurfaceSetBreakpoint, caller?.Handle ?? 0, asked, again: false,
            OperateJson.Default.BreakpointSetWire, out BreakpointSetWire? taken,
            out string? refusal, out XmipStatus status);

        id = taken?.Id;
        said = taken?.Said ?? refusal ?? string.Empty;
        uncertain = status == XmipStatus.Truncated;
        return set;
    }

    /// <summary>The paused Journey <paramref name="journey"/> opened, with
    /// the page of the Section <paramref name="at"/> names; or the refusal, in
    /// words.</summary>
    public bool TryPausedJourney(
        HeldCaller? caller,
        XmipPausedJourneyRecord journey,
        (int Section, uint Page) at,
        [NotNullWhen(true)] out XmipOpenedJourney? opened,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(journey);

        string asked = JsonSerializer.Serialize(
            new XmipJourneyAskedWire(journey.Node, journey.Journey, at.Section, at.Page),
            OperateJson.Default.XmipJourneyAskedWire);
        bool read = TryTaken(
            RuntimeExports.SurfacePausedJourney, caller?.Handle ?? 0, asked, again: true,
            OperateJson.Default.OpenedWire, out OpenedWire? said, out refusal, out _);

        opened = said?.Opened(journey.Node);
        return read;
    }
}
