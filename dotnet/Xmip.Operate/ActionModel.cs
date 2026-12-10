namespace Xmip.Operate;

// An action belongs to the type of an object; the type implements the trait
// that declares its actions (ADR-0052, amendment 2026-12-09). The model is
// Rust's, xmip-core-action, declared once as static data and read here from
// the runtime library (xmip_operate.h section 30): nothing in this file
// keeps a second copy of a type, an action, a word or a reason.

/// <summary>
/// What an action is, closed: the header's <c>XMIP_ACTION_KIND_*</c>
/// (<c>action::ActionKind</c>).
/// </summary>
public enum ActionKind
{
    /// <summary>Taken at the node that owns the object, through its door.</summary>
    Act = 0,

    /// <summary>A change to cluster.xmip, signed and rolled out the usual
    /// way; never a patch of a running node.</summary>
    Configure = 1,

    /// <summary>What changes what a machine trusts, its firewall rules
    /// included, done by the machine's owner (ADR-0034).</summary>
    Outside = 2,

    /// <summary>Declared, so a surface shows it, and taken nowhere yet.</summary>
    NotYetAvailable = 3,
}

/// <summary>
/// One action a type declares (<c>action::Action</c>), as
/// <c>xmip_action_types_v1</c> writes it.
/// </summary>
/// <param name="Id">Its typed identifier: the type's number in the high
/// sixteen bits, the action's in the low.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Name">How a person calls it: Replay, Resume.</param>
/// <param name="Word">How a line calls it: replay, resume.</param>
/// <param name="Says">What it does, one sentence.</param>
/// <param name="Who">Who may take it.</param>
/// <param name="When">The states it applies in; every state where empty.</param>
/// <param name="Otherwise">Each state it is greyed in, and why.</param>
public sealed record ActionDeclared(
    uint Id,
    ActionKind Kind,
    string Name,
    string Word,
    string Says,
    string Who,
    IReadOnlyList<string> When,
    IReadOnlyList<KeyValuePair<string, string>> Otherwise);

/// <summary>
/// A type and the actions it declares (<c>action::ObjectType</c>).
/// </summary>
/// <param name="Number">Its number: 1 to 0x7FFF Xmip's, 0x8000 and up a
/// module's.</param>
/// <param name="Word">How a line names it: message, journey, subscription.</param>
/// <param name="Name">How a person names it: Message, Journey.</param>
/// <param name="Called">How a sentence calls one: a Message.</param>
/// <param name="Key">What one is listed by: its identifier, its name.</param>
/// <param name="Actions">Every action it declares, in order.</param>
public sealed record ObjectType(
    ushort Number,
    string Word,
    string Name,
    string Called,
    string Key,
    IReadOnlyList<ActionDeclared> Actions)
{
    /// <summary>What its actions are audited under: an action on one is
    /// recorded as <c>&lt;Audited&gt;.&lt;action word&gt;</c>, journey.resume,
    /// event.pause.</summary>
    public string Audited { get; init; } = Word;
}

/// <summary>
/// What an object a surface lists is, as an action needs it: the .NET side
/// of <c>action::Actionable</c>. Whatever view or Report found it, the
/// same actions apply to it — its type's.
/// </summary>
public interface IActionable
{
    /// <summary>The number of its type (<see cref="ObjectType.Number"/>).</summary>
    public ushort TypeNumber { get; }

    /// <summary>The node that owns it, which decides every act on it.</summary>
    public string Node { get; }

    /// <summary>What it is called there: an identifier or a name.</summary>
    public string Target { get; }

    /// <summary>The state it was found in, as the runtime words it: what an
    /// act carries as expected, and what greys an action.</summary>
    public string State { get; }
}

/// <summary>
/// What an operator sees before confirming an action on objects
/// (<c>xmip_action_preview_v1</c>).
/// </summary>
/// <param name="Action">The action's typed identifier.</param>
/// <param name="Type">Its type's name.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its name.</param>
/// <param name="Asks">The one sentence a confirmation asks.</param>
/// <param name="Acts">How many of the objects it applies to.</param>
/// <param name="Objects">Each object, in the order given.</param>
public sealed record ActionPreview(
    uint Action,
    string Type,
    ActionKind Kind,
    string Name,
    string Asks,
    int Acts,
    IReadOnlyList<ObjectPreview> Objects);

/// <summary>One object of a preview: whether the action applies to it, and
/// why not — the reason a surface greys it with.</summary>
public sealed record ObjectPreview(string Node, string Target, bool Applies, string Said);

/// <summary>
/// The number of each type Xmip declares, as <c>xmip-core-action</c>'s
/// statics carry it: what a listed record says it is. A test holds each to
/// the runtime's descriptor (<see cref="RuntimeActions.Of"/>), so the two
/// never drift.
/// </summary>
public static class ObjectTypeNumber
{
    /// <summary>A Message: Replay, where it has no Journey.</summary>
    public const ushort Message = 1;

    /// <summary>A Journey: Resume and Dismiss, where it failed.</summary>
    public const ushort Journey = 2;

    /// <summary>A Subscription: Pause and Resume.</summary>
    public const ushort Subscription = 3;

    /// <summary>An Event subscription: Pause, Resume and Remove.</summary>
    public const ushort EventSubscription = 4;

    /// <summary>A Send Port: Pause and Resume, at its node's door.</summary>
    public const ushort SendPort = 5;

    /// <summary>A Receive Location: Pause and Resume, at its node's door.</summary>
    public const ushort ReceiveLocation = 6;

    /// <summary>A setting of cluster.xmip.</summary>
    public const ushort Setting = 7;

    /// <summary>An identity, a person's data about.</summary>
    public const ushort Identity = 8;

    /// <summary>A firewall crossing a machine's owner opens or closes.</summary>
    public const ushort FirewallCrossing = 9;

    /// <summary>A node: Pause and Resume, everything it runs held.</summary>
    public const ushort Node = 10;

    /// <summary>A stage of a node, receive, process or send, by a scope where
    /// it begins, such as <c>&lt;node&gt;/SendPort</c>: Pause and
    /// Resume.</summary>
    public const ushort Stage = 11;

    /// <summary>A Work Process: Pause and Resume, at its node's door.</summary>
    public const ushort WorkProcess = 12;
}

/// <summary>
/// The states a listed record is found in where its list carries none, as
/// <c>action::Actionable::state</c> words them: a Message in a Dead Message
/// Queue has no Journey, and a failed Message's Journey is Failed.
/// </summary>
public static class ObjectState
{
    /// <summary>A Message with no Journey: a Dead Message (ADR-0052,
    /// amendment 2026-12-09).</summary>
    public const string NoJourney = "no Journey";

    /// <summary>A Journey that failed.</summary>
    public const string Failed = "Failed";
}

/// <summary>
/// A thing the topology draws that an action bar takes: a Send Port or a
/// Receive Location, at its node, known by its scope, as the runtime keys
/// both, in the mood it was found in.
/// </summary>
/// <param name="TypeNumber"><see cref="ObjectTypeNumber.SendPort"/> or
/// <see cref="ObjectTypeNumber.ReceiveLocation"/>.</param>
/// <param name="Node">The node it runs on.</param>
/// <param name="Target">Its scope: <c>&lt;node&gt;/SendPort/&lt;Port&gt;</c> or
/// <c>&lt;node&gt;/ReceivePort/&lt;Port&gt;/ReceiveLocation/&lt;Location&gt;</c>,
/// <c>&lt;node&gt;/ReceiveLocation/&lt;Location&gt;</c> where it has no Port
/// (ADR-0027, amendment 2026-12-09).</param>
/// <param name="State">Its mood's word, as found.</param>
public sealed record ScopeObject(ushort TypeNumber, string Node, string Target, string State)
    : IActionable;
