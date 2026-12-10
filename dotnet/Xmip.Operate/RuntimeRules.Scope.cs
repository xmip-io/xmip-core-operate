using Xmip.Abi.Module;

namespace Xmip.Operate;

// Section 7's scope rules: containment, the one wildcard, whether a run is
// shown, a scope's parts and the node and stage it is on.
public sealed partial class RuntimeRules
{
    // A scope is this deep or less, nearly always: its parts are asked for
    // into this many first.
    private const int Deep = 16;

    /// <summary>Whether <paramref name="candidate"/> is <paramref name="scope"/>
    /// or sits beneath it — <c>node::Scope::contains</c>.</summary>
    public bool Contains(string scope, string candidate)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(candidate);

        Check(RuntimeExports.ScopeContains(scope, candidate, out byte contains));
        return contains != 0;
    }

    /// <summary>Whether <paramref name="candidate"/> is what
    /// <paramref name="pattern"/> names by the one wildcard —
    /// <c>node::wildcard::matches</c>.</summary>
    public bool Matches(string candidate, string pattern)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(pattern);

        Check(RuntimeExports.ScopeMatches(candidate, pattern, out byte matches));
        return matches != 0;
    }

    /// <summary>The segments of a scope's path, top first —
    /// <c>node::Scope::segments</c>. The root has none.</summary>
    public string[] Parts(string scope)
    {
        // Each part borrows from the scope's bytes, held here until read.
        scoped ReadOnlySpan<byte> held;

        unsafe
        {
            held = HeldUtf8.Of(scope, stackalloc byte[Small]);
        }

        return NativeAnswer.Ask<ReadOnlySpan<byte>, XmipStr, string[]>(
            held,
            Deep,
            static (text, parts, out needed) =>
                RuntimeExports.ScopeParts(text, parts, (nuint)parts.Length, out needed),
            static (_, status, parts) => Check(status) ? Read(parts) : []);
    }

    /// <summary>
    /// Where a scope sits — <c>node::Scope::node</c> and
    /// <c>node::Scope::stage</c>: the node it is on, the segment after the
    /// node marker beneath the cluster, and the stage of the message path it is
    /// on beneath that node or, on no node, beneath the cluster. Each is empty
    /// where there is none; the cluster is never a node.
    /// </summary>
    public (string Node, string Stage) Node(string scope)
    {
        // The node borrows from the scope's bytes, held here until read; the
        // stage is the library's static text.
        scoped ReadOnlySpan<byte> held;

        unsafe
        {
            held = HeldUtf8.Of(scope, stackalloc byte[Small]);
        }

        Check(RuntimeExports.ScopeNode(held, out XmipStr node, out XmipStr stage));

        unsafe
        {
            return (node.Read(), stage.Read());
        }
    }
}
