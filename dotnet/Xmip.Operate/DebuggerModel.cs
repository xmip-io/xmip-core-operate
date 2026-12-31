namespace Xmip.Operate;

/// <summary>
/// The debugger of a cluster, as any node of it answers
/// (<c>xmip_operate.h</c> section 33).
/// </summary>
/// <param name="Cluster">The cluster's scope: what an act names it by.</param>
/// <param name="Node">The node that answered, which takes every act on the
/// debugger, its breakpoints and its paused Journeys.</param>
/// <param name="Active">Whether Journeys pause at its breakpoints.</param>
/// <param name="By">Who activated or deactivated it last.</param>
/// <param name="Breakpoints">Each breakpoint set.</param>
/// <param name="Paused">Each Journey paused, in the order they paused.</param>
public sealed record DebuggerState(
    string Cluster,
    string Node,
    bool Active,
    string By,
    IReadOnlyList<BreakpointRecord> Breakpoints,
    IReadOnlyList<XmipPausedJourneyRecord> Paused) : IActionable
{
    /// <summary><see cref="ObjectTypeNumber.Debugger"/>: Activate and
    /// Deactivate.</summary>
    public ushort TypeNumber => ObjectTypeNumber.Debugger;

    /// <summary>The cluster's scope.</summary>
    public string Target => Cluster;

    /// <summary>active, or not active.</summary>
    public string State => Active ? "active" : "not active";
}

/// <summary>A breakpoint, on a Subscription of every node of the cluster or
/// of one.</summary>
/// <param name="Id">Its identifier: what an act names it by.</param>
/// <param name="Scope">The Subscription's scope it stands on.</param>
/// <param name="Expression">The Expression a Message's properties must hold,
/// null for any Message.</param>
/// <param name="FromHit">The first Journey to reach it that pauses, counted
/// from 1.</param>
/// <param name="All">Whether every Journey that reaches it pauses, else one
/// at a time.</param>
/// <param name="Journey">The only Journey it is for, null for any.</param>
/// <param name="By">Who set it.</param>
/// <param name="Set">When it was set.</param>
/// <param name="Hits">How many Journeys reached it.</param>
/// <param name="Node">The node that answered, which takes an act on
/// it.</param>
public sealed record BreakpointRecord(
    string Id,
    string Scope,
    string? Expression,
    ulong FromHit,
    bool All,
    string? Journey,
    string By,
    DateTimeOffset Set,
    ulong Hits,
    string Node) : IActionable
{
    /// <summary><see cref="ObjectTypeNumber.Breakpoint"/>: Remove.</summary>
    public ushort TypeNumber => ObjectTypeNumber.Breakpoint;

    /// <summary>The breakpoint's identifier.</summary>
    public string Target => Id;

    /// <summary>A breakpoint has no state.</summary>
    public string State => string.Empty;
}

/// <summary>A Journey paused at a breakpoint, before its Subscription's
/// destination took it.</summary>
/// <param name="Journey">Its identifier: what an act names it by.</param>
/// <param name="Breakpoint">The breakpoint's identifier.</param>
/// <param name="Message">Its Message's identifier.</param>
/// <param name="PausedAt">The node it paused on, which may have stopped
/// since.</param>
/// <param name="Subscription">The Subscription it paused at.</param>
/// <param name="Place">Its place among the paused, oldest lowest.</param>
/// <param name="Paused">When it paused.</param>
/// <param name="Node">The node that answered, which takes its
/// Resume.</param>
public sealed record XmipPausedJourneyRecord(
    string Journey,
    string Breakpoint,
    string Message,
    string PausedAt,
    string Subscription,
    ulong Place,
    DateTimeOffset Paused,
    string Node) : IActionable
{
    /// <summary><see cref="ObjectTypeNumber.Journey"/>: Resume.</summary>
    public ushort TypeNumber => ObjectTypeNumber.Journey;

    /// <summary>The Journey's identifier.</summary>
    public string Target => Journey;

    /// <summary>Paused.</summary>
    public string State => ObjectState.Paused;
}

/// <summary>One paused Journey opened: what its Message carries, and a page
/// of one Section's content.</summary>
/// <param name="Journey">The Journey.</param>
/// <param name="Context">The Message's Context, name by name.</param>
/// <param name="Properties">What the Message promoted, name by name.</param>
/// <param name="Sections">Its Sections, in their order.</param>
/// <param name="Section">Which Section the content is of.</param>
/// <param name="Page">Which page of it, counted from 0.</param>
/// <param name="Pages">How many pages the Section has.</param>
/// <param name="Content">The page's bytes.</param>
public sealed record XmipOpenedJourney(
    XmipPausedJourneyRecord Journey,
    IReadOnlyDictionary<string, string?> Context,
    IReadOnlyDictionary<string, string?> Properties,
    IReadOnlyList<SectionRecord> Sections,
    int Section,
    uint Page,
    uint Pages,
    IReadOnlyList<byte> Content);

/// <summary>A Section of a Message: its name, what it holds, the encoding its
/// text is in, where it is text and that is known, and how many bytes.</summary>
public sealed record SectionRecord(string Name, string? MediaType, string? Encoding, ulong? Length);

/// <summary>A breakpoint to set (<c>xmip_surface_set_breakpoint_v1</c>).</summary>
/// <param name="Scope">The Subscription's scope,
/// <c>&lt;cluster&gt;/subscription/&lt;name&gt;</c> on every node or
/// <c>&lt;cluster&gt;/node/&lt;node&gt;/subscription/&lt;name&gt;</c> on
/// one.</param>
/// <param name="Expression">The Expression a Message's properties must
/// hold.</param>
/// <param name="FromHit">The first hit that pauses; 0 for the first.</param>
/// <param name="All">Whether every Journey that reaches it pauses.</param>
/// <param name="Journey">The only Journey it is for.</param>
/// <param name="Id">The breakpoint it replaces.</param>
public sealed record BreakpointAsked(
    string Scope, string? Expression, ulong FromHit, bool All, string? Journey, string? Id);

internal sealed record DebuggerAskedWire(string Node, ulong PausedAfter);

internal sealed record BreakpointSetWire(string Id, string Said);

internal sealed record XmipJourneyAskedWire(string Node, string Journey, int Section, uint Page);

internal sealed record BreakpointWire(
    string Id, string Scope, string? Expression, ulong FromHit, bool All, string? Journey,
    string By, long SetUnixNanos, ulong Hits)
{
    internal BreakpointRecord Record(string node) => new(
        Id, Scope, Expression, FromHit, All, Journey, By, DebuggerWire.At(SetUnixNanos), Hits,
        node);
}

internal sealed record PausedWire(
    string Journey, string Breakpoint, string Message, string Node, string Subscription,
    ulong Place, long PausedUnixNanos)
{
    internal XmipPausedJourneyRecord Record(string node) => new(
        Journey, Breakpoint, Message, Node, Subscription, Place,
        DebuggerWire.At(PausedUnixNanos), node);
}

internal sealed record DebuggerWire(
    string Cluster, string Node, bool Active, string By,
    IReadOnlyList<BreakpointWire> Breakpoints, IReadOnlyList<PausedWire> Paused)
{
    internal static DateTimeOffset At(long nanos) =>
        DateTimeOffset.UnixEpoch.AddTicks(nanos / 100);
}

internal sealed record NamedWire(string Name, string? Value);

internal sealed record ContentWire(int Section, uint Page, uint Pages, byte[] Base64);

internal sealed record OpenedWire(
    PausedWire Paused, IReadOnlyList<NamedWire> Context, IReadOnlyList<NamedWire> Properties,
    IReadOnlyList<SectionRecord> Sections, ContentWire Content)
{
    internal XmipOpenedJourney Opened(string node) => new(
        Paused.Record(node), Named(Context), Named(Properties), Sections,
        Content.Section, Content.Page, Content.Pages, Content.Base64);

    // A name said twice keeps its last value.
    private static Dictionary<string, string?> Named(IReadOnlyList<NamedWire> pairs)
    {
        Dictionary<string, string?> named = [];
        foreach (NamedWire pair in pairs)
        {
            named[pair.Name] = pair.Value;
        }

        return named;
    }
}
