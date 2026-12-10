using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

// Section 7's capability rules: what a node declared, read from the record it
// publishes or from one entry of a run's node list.
public sealed partial class RuntimeRules
{
    // A node declares a few Node capabilities, nearly always: they are asked
    // for into this many first (ADR-0056, amendment 2026-11-24).
    private const int Few = 8;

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

        // The node borrows from the scope's bytes and the Node capabilities
        // from the evidence's, both held here until read.
        // Uninitialized under SkipLocalsInit: every slot is written before
        // it is read.
        scoped Answering asking;

        unsafe
        {
            asking = new()
            {
                Scope = HeldUtf8.Of(scope, stackalloc byte[Small]),
                Held = HeldUtf8.Of(evidence, stackalloc byte[Small]),
                Node = stackalloc XmipStr[1],
                Roles = stackalloc XmipStr[RoleWords.Count],
                Said = stackalloc byte[Small],
                Counts = stackalloc nuint[Answering.Slots],
            };
        }

        return NativeAnswer.Ask<Answering, XmipStr, DeclaredCapability?>(
            asking,
            Few,
            static (state, named, out needed) => RuntimeExports.CapabilityPublished(
                state.Scope,
                state.Held,
                out state.Node[0],
                state.Roles,
                (nuint)state.Roles.Length,
                out state.Counts[Answering.RolesCount],
                named,
                (nuint)named.Length,
                out needed,
                state.Said,
                (nuint)state.Said.Length,
                out state.Counts[Answering.SaidLength]),
            static (state, status, named) => status == XmipStatus.NotFound
                ? null
                : Capability(state, status, named));
    }

    /// <summary>
    /// One entry of a run's node list — <c>&lt;node&gt;=receiving+sending</c>,
    /// or a bare name — as <c>node::Capability::from_entry</c> reads it. A
    /// refused entry keeps its name and carries its refusal (ADR-0055).
    /// </summary>
    public DeclaredCapability Entry(string entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        // The node borrows from the entry's bytes, held here until read.
        scoped Answering asked;

        unsafe
        {
            asked = new()
            {
                Held = HeldUtf8.Of(entry, stackalloc byte[Small]),
                Node = stackalloc XmipStr[1],
                Roles = stackalloc XmipStr[RoleWords.Count],
                Said = stackalloc byte[Small],
                Counts = stackalloc nuint[Answering.Slots],
            };
        }

        XmipStatus status = RuntimeExports.CapabilityEntry(
            asked.Held,
            out asked.Node[0],
            asked.Roles,
            (nuint)asked.Roles.Length,
            out asked.Counts[Answering.RolesCount],
            asked.Said,
            (nuint)asked.Said.Length,
            out asked.Counts[Answering.SaidLength]);

        return Capability(asked, status, []);
    }

    // A declaration read: its refusal where Invalid answered one, else its
    // roles and Node capabilities. The node is written by either answer only.
    private static DeclaredCapability Capability(
        Answering asked, XmipStatus status, ReadOnlySpan<XmipStr> named)
    {
        bool refused = status == XmipStatus.Invalid;
        string node;

        if (!refused)
        {
            Check(status);
        }

        unsafe
        {
            node = asked.Node[0].Read();
        }

        return refused
            ? new DeclaredCapability(node, [], [], Sentence(asked))
            : new DeclaredCapability(
                node,
                Read(asked.Roles[..(int)asked.Counts[Answering.RolesCount]]),
                Read(named),
                string.Empty);
    }

    // A refusal longer than its room is cut at it: every refusal names a few
    // words and the stage words, far short of it.
    private static string Sentence(Answering asked)
    {
        nuint length = Math.Min(asked.Counts[Answering.SaidLength], (nuint)asked.Said.Length);

        return Encoding.UTF8.GetString(asked.Said[..(int)length]);
    }

    // What a role declaration's answer is written into beside the buffer it
    // asks for: the roles, static words; the node, a borrow of the bytes
    // held; the refusal, cut at its room; and how many of each were written.
    private ref struct Answering
    {
        internal const int RolesCount = 0;
        internal const int SaidLength = 1;
        internal const int Slots = 2;

        internal string Text { get; init; }
        internal ReadOnlySpan<byte> Scope { get; init; }
        internal ReadOnlySpan<byte> Held { get; init; }
        internal Span<XmipStr> Node { get; init; }
        internal Span<XmipStr> Roles { get; init; }
        internal Span<byte> Said { get; init; }
        internal Span<nuint> Counts { get; init; }
    }
}
