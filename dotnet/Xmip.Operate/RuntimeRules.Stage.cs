using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 7's stage, role and capability rules: what a stage counts, whether
// it pauses, what a thing at it is called, the roles a declaration names, the
// stages each serves and what a node declaring them is for, and a node's
// declared capability; and the stage and role words, read as it loads.
public sealed partial class RuntimeRules
{
    /// <summary>What a stage counts — <c>observe::Counted::at</c>: Streams at
    /// receive, Journeys in process, Messages at send. Null for a word that is
    /// no stage.</summary>
    public Counted? StageCounted(string stage)
    {
        using PinnedStr word = XmipStr.Pin(stage);
        int counted = 0;

        unsafe
        {
            return _stageCounted(word.Value, &counted) == 0 ? (Counted)counted : null;
        }
    }

    /// <summary>Whether an operator may pause a stage —
    /// <c>node::Stage::pausable</c>. Null for a word that is no stage.</summary>
    public bool? Pausable(string stage)
    {
        using PinnedStr word = XmipStr.Pin(stage);
        byte pausable = 0;

        unsafe
        {
            return _stagePausable(word.Value, &pausable) == 0 ? pausable != 0 : null;
        }
    }

    /// <summary>What a thing configured at a stage is called — Receive
    /// Location, Subscription, Send Location: <c>node::Stage::location</c>.
    /// Null for a word that is no stage.</summary>
    public string? Location(string stage)
    {
        using PinnedStr word = XmipStr.Pin(stage);
        XmipStr text;

        unsafe
        {
            return _stageLocation(word.Value, &text) == 0 ? text.Read() : null;
        }
    }

    /// <summary>A stage as a person reads it — Receive, Work Process, Send:
    /// <c>node::Stage::title</c>. Null for a word that is no stage.</summary>
    public string? Title(string stage)
    {
        using PinnedStr word = XmipStr.Pin(stage);
        XmipStr text;

        unsafe
        {
            return _stageTitle(word.Value, &text) == 0 ? text.Read() : null;
        }
    }

    /// <summary>
    /// The roles a declaration names, each once and in the order a
    /// declaration is said in — <c>node::NodeRole::declared</c>. A
    /// declaration naming any other word declares no role, and
    /// <paramref name="refusal"/> is the REFUSED sentence naming it
    /// (ADR-0055); otherwise it is empty.
    /// </summary>
    public IReadOnlyList<string> Declared(string declared, out string refusal)
    {
        ArgumentNullException.ThrowIfNull(declared);

        byte[] bytes = Encoding.UTF8.GetBytes(declared);
        XmipStr[] roles = new XmipStr[RoleWords.Count];
        byte[] said = [];
        nuint count = 0;
        nuint saidLength = Small;
        int status;

        // Asked again only when the refusal did not fit the first buffer.
        do
        {
            said = new byte[saidLength];

            fixed (byte* data = bytes)
            fixed (XmipStr* into = roles)
            fixed (byte* sentence = said)
            {
                unsafe
                {
                    status = _declared(
                        new XmipStr(data, (nuint)bytes.Length), into, (nuint)roles.Length, &count,
                        sentence, (nuint)said.Length, &saidLength);
                }
            }
        }
        while (saidLength > (nuint)said.Length);

        if (status == (int)XmipStatus.Invalid)
        {
            refusal = Encoding.UTF8.GetString(said, 0, checked((int)saidLength));
            return [];
        }

        Check(status);
        refusal = string.Empty;

        // Static words: they outlive the call.
        unsafe
        {
            return [.. roles.Take(checked((int)count)).Select(role => role.Read())];
        }
    }

    /// <summary>
    /// The stages of the message path a role serves, in path order —
    /// <c>node::NodeRole::stages</c>: one for receiving, work-processing and
    /// sending, none for a role off the path. Empty for a word that is no
    /// role.
    /// </summary>
    public IReadOnlyList<string> RoleStages(string role)
    {
        ArgumentNullException.ThrowIfNull(role);

        using PinnedStr text = XmipStr.Pin(role);
        XmipStr* stages = stackalloc XmipStr[StageWords.Count];
        nuint count = 0;
        int status;

        unsafe
        {
            status = _roleStages(text.Value, stages, (nuint)StageWords.Count, &count);
        }

        if (status == (int)XmipStatus.NotFound)
        {
            return [];
        }

        Check(status);
        return Read(stages, count);
    }

    /// <summary>
    /// What a node declaring <paramref name="roles"/> is for —
    /// <c>node::NodeRole::purpose</c>: each role as one declaration says it,
    /// with its meaning, one per line, or <c>declares no role</c>. The roles
    /// are read as <see cref="Declared"/> reads a declaration, a topology
    /// node's roles among them; one naming a word that is no role is answered
    /// with the REFUSED sentence naming it instead (ADR-0055). The one
    /// purpose every surface shows (ADR-0056, amendment 2026-11-13).
    /// </summary>
    public string Purpose(string roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        using PinnedStr text = XmipStr.Pin(roles);
        byte[] said = new byte[Small];
        nuint length = 0;
        int status;

        // Asked again, at its true length, only when it did not fit.
        unsafe
        {
            fixed (byte* into = said)
            {
                status = _purpose(text.Value, into, (nuint)said.Length, &length);
            }

            if (length > (nuint)said.Length)
            {
                said = new byte[checked((int)length)];

                fixed (byte* into = said)
                {
                    status = _purpose(text.Value, into, (nuint)said.Length, &length);
                }
            }
        }

        if (status != (int)XmipStatus.Invalid)
        {
            Check(status);
        }

        return Encoding.UTF8.GetString(said, 0, checked((int)length));
    }

    /// <summary>
    /// What the node a health record sits beneath declared, when the record is
    /// the capability record it publishes —
    /// <c>observe::capability::declared</c>. Null for any other record. A
    /// refused declaration carries its refusal and no role (ADR-0055).
    /// </summary>
    public DeclaredCapability? Published(string scope, string evidence)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(evidence);

        using PinnedStr scopeText = XmipStr.Pin(scope);
        using PinnedStr evidenceText = XmipStr.Pin(evidence);
        XmipStr* roles = stackalloc XmipStr[RoleWords.Count];
        byte* said = stackalloc byte[Small];
        XmipStr node;
        nuint count = 0;
        nuint saidLength = 0;
        int status;

        // Its Node capabilities, borrowed from the evidence pinned above:
        // asked with room for a few, and again with room for all where it
        // declares more (ADR-0056, amendment 2026-11-24).
        XmipStr[] named = new XmipStr[8];
        nuint namedCount = 0;
        bool asking;

        do
        {
            unsafe
            {
                fixed (XmipStr* capabilities = named)
                {
                    status = _published(
                        scopeText.Value, evidenceText.Value, &node, roles, (nuint)RoleWords.Count,
                        &count, capabilities, (nuint)named.Length, &namedCount,
                        said, Small, &saidLength);
                }
            }

            asking = status == (int)XmipStatus.Ok && namedCount > (nuint)named.Length;

            if (asking)
            {
                named = new XmipStr[checked((int)namedCount)];
            }
        }
        while (asking);

        if (status == (int)XmipStatus.NotFound)
        {
            return null;
        }

        if (status == (int)XmipStatus.Invalid)
        {
            unsafe
            {
                return new DeclaredCapability(node.Read(), [], [], Sentence(said, saidLength));
            }
        }

        Check(status);
        unsafe
        {
            fixed (XmipStr* capabilities = named)
            {
                return new DeclaredCapability(
                    node.Read(), Read(roles, count), Read(capabilities, namedCount),
                    string.Empty);
            }
        }
    }

    /// <summary>
    /// One entry of a run's node list — <c>&lt;node&gt;=receiving+sending</c>,
    /// or a bare name — as <c>node::Capability::from_entry</c> reads it. A
    /// refused entry keeps its name and carries its refusal (ADR-0055).
    /// </summary>
    public DeclaredCapability Entry(string entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        using PinnedStr text = XmipStr.Pin(entry);
        XmipStr* roles = stackalloc XmipStr[RoleWords.Count];
        byte* said = stackalloc byte[Small];
        XmipStr node;
        nuint count = 0;
        nuint saidLength = 0;
        int status;

        unsafe
        {
            status = _entry(
                text.Value, &node, roles, (nuint)RoleWords.Count, &count, said, Small, &saidLength);
        }

        if (status == (int)XmipStatus.Invalid)
        {
            unsafe
            {
                return new DeclaredCapability(node.Read(), [], [], Sentence(said, saidLength));
            }
        }

        Check(status);
        unsafe
        {
            return new DeclaredCapability(node.Read(), Read(roles, count), [], string.Empty);
        }
    }

    // The stage words and the role words, read once as the library loads:
    // asked for the count, then filled.
    private static string[] Words(delegate* unmanaged[Cdecl]<XmipStr*, nuint, nuint*, int> words)
    {
        nuint count = 0;

        unsafe
        {
            Check(words(null, 0, &count));
        }

        XmipStr[] found = new XmipStr[count];

        fixed (XmipStr* into = found)
        {
            unsafe
            {
                Check(words(into, count, &count));
            }
        }

        unsafe
        {
            return [.. found.Select(word => word.Read())];
        }
    }
}
