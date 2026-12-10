using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 7's stage and role rules: what a stage counts, whether it pauses,
// what a thing at it is called, the roles a declaration names, the stages
// each serves and what a node declaring them is for. Every word answered is
// the library's static text.
public sealed partial class RuntimeRules
{
    /// <summary>What a stage counts — <c>observe::Counted::at</c>: Streams at
    /// receive, Journeys in process, Messages at send. Null for a word that is
    /// no stage.</summary>
    public Counted? StageCounted(string stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return RuntimeExports.StageCounted(stage, out Counted counted) == XmipStatus.Ok
            ? counted
            : null;
    }

    /// <summary>Whether an operator may pause a stage —
    /// <c>node::Stage::pausable</c>. Null for a word that is no stage.</summary>
    public bool? Pausable(string stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return RuntimeExports.StagePausable(stage, out byte pausable) == XmipStatus.Ok
            ? pausable != 0
            : null;
    }

    /// <summary>What a thing configured at a stage is called — Receive
    /// Location, Subscription, Send Location: <c>node::Stage::location</c>.
    /// Null for a word that is no stage.</summary>
    public string? Location(string stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return Said(RuntimeExports.StageLocation(stage, out XmipStr location), location);
    }

    /// <summary>A stage as a person reads it — Receive, Work Process, Send:
    /// <c>node::Stage::title</c>. Null for a word that is no stage.</summary>
    public string? Title(string stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return Said(RuntimeExports.StageTitle(stage, out XmipStr title), title);
    }

    /// <summary>
    /// The roles a declaration names, each once and in the order a
    /// declaration is said in — <c>node::NodeRole::declared</c>, in
    /// <paramref name="roles"/>: none for an empty declaration. A declaration
    /// naming any other word declares no role: false, and
    /// <paramref name="refusal"/> is the REFUSED sentence naming it
    /// (ADR-0055).
    /// </summary>
    public bool TryDeclared(
        string declared,
        [NotNullWhen(true)] out IReadOnlyList<string>? roles,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(declared);

        scoped Answering asking;

        unsafe
        {
            asking = new()
            {
                Text = declared,
                Roles = stackalloc XmipStr[RoleWords.Count],
                Counts = stackalloc nuint[Answering.Slots],
            };
        }

        // The refusal is what may be long: asked again only when it did not
        // fit.
        (string[]? named, refusal) = NativeAnswer.Ask<Answering, (string[]?, string?)>(
            asking,
            Small,
            static (state, said, out needed) => RuntimeExports.RoleDeclared(
                state.Text,
                state.Roles,
                (nuint)state.Roles.Length,
                out state.Counts[Answering.RolesCount],
                said,
                (nuint)said.Length,
                out needed),
            static (state, status, said) => status == XmipStatus.Invalid
                ? (null, Encoding.UTF8.GetString(said))
                : Check(status)
                    ? (Read(state.Roles[..(int)state.Counts[Answering.RolesCount]]), null)
                    : (null, $"the runtime answered a declaration with {status}"));

        if (named is null)
        {
            roles = null;
            refusal ??= string.Empty;
            return false;
        }

        roles = named;
        refusal = null;
        return true;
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

        return NativeAnswer.Ask<string, XmipStr, string[]>(
            role,
            StageWords.Count,
            static (text, stages, out needed) =>
                RuntimeExports.RoleStages(text, stages, (nuint)stages.Length, out needed),
            static (_, status, stages) => status == XmipStatus.NotFound
                ? []
                : Check(status) ? Read(stages) : []);
    }

    /// <summary>
    /// What a node declaring <paramref name="roles"/> is for —
    /// <c>node::NodeRole::purpose</c>: each role as one declaration says it,
    /// with its meaning, one per line, or <c>declares no role</c>. The roles
    /// are read as <see cref="TryDeclared"/> reads a declaration, a topology
    /// node's roles among them; one naming a word that is no role is answered
    /// with the REFUSED sentence naming it instead (ADR-0055). The one
    /// purpose every surface shows (ADR-0056, amendment 2026-11-13).
    /// </summary>
    public string Purpose(string roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        return NativeAnswer.Ask<string, string>(
            roles,
            Small,
            static (text, said, out needed) =>
                RuntimeExports.RolePurpose(text, said, (nuint)said.Length, out needed),
            static (_, status, said) => status == XmipStatus.Invalid || Check(status)
                ? Encoding.UTF8.GetString(said)
                : string.Empty);
    }
}
