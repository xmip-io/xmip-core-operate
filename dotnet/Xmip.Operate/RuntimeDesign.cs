using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json.Nodes;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 10 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: the
/// cluster's <c>cluster.xmip</c> read, edited and sliced (ADR-0064, amendment
/// 2026-10-03; ADR-0031, amendment 2026-10-05). The views, a Xmip
/// Application's routes, a filter's text and structure, every edit and the
/// slicing are <c>xmip-core-configure</c>'s, forwarded by the runtime's
/// library; this binds each of the six once for every .NET surface, and the
/// Operation Desktop's Configure page draws what they answer.
/// </summary>
/// <remarks>One instance serves a whole process from any thread. Answers are
/// returned in memory. Topology also reads configuration dependencies relative
/// to the source file; other pure design calls use only their input.</remarks>
public sealed class RuntimeDesign
{
    // What a cluster's file is in practice, so one call answers; a longer
    // answer is asked for again at its true length.
    private const int Answer = 64 * 1024;

    internal RuntimeDesign()
    {
    }

    /// <summary>The symbols this binds, each of which a runtime must
    /// export.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.ClusterViewsEntrypoint,
        OperateAbi.ClusterTopologyEntrypoint,
        OperateAbi.FilterStructureEntrypoint,
        OperateAbi.FilterTextEntrypoint,
        OperateAbi.ClusterEditEntrypoint,
        OperateAbi.ClusterSlicesEntrypoint,
        OperateAbi.ClusterSignedSliceEntrypoint,
    ];

    /// <summary>The cluster's file <paramref name="cluster"/> as one view per
    /// artifact kind, the header's JSON, in <paramref name="views"/>. False,
    /// with the reader's sentence in <paramref name="refusal"/>, when the text
    /// is not TOML.</summary>
    public bool TryViews(
        string cluster,
        [NotNullWhen(true)] out string? views,
        [NotNullWhen(false)] out string? refusal)
    {
        return TryCall(RuntimeExports.ClusterViews, cluster, string.Empty, out views, out refusal);
    }

    /// <summary>Configured topology, projected onto supplied live Storage standing.</summary>
    public bool TryTopology(
        string cluster,
        string file,
        [NotNullWhen(true)] out string? publication,
        [NotNullWhen(false)] out string? refusal,
        string observed = "")
    {
        JsonObject argument = new() { ["file"] = file, ["observed"] = observed };
        return TryCall(RuntimeExports.ClusterTopology, cluster, argument.ToJsonString(),
            out publication, out refusal);
    }

    /// <summary>A filter's text as its rows and groups. False, with the
    /// sentence, when it does not compile.</summary>
    public bool TryFilterStructure(
        string filter,
        [NotNullWhen(true)] out string? structure,
        [NotNullWhen(false)] out string? refusal)
    {
        return TryCall(
            RuntimeExports.FilterStructure, filter, string.Empty, out structure, out refusal);
    }

    /// <summary>Rows and groups as the filter's canonical text. False, with
    /// the sentence, when they are not a filter's.</summary>
    public bool TryFilterText(
        string structure,
        [NotNullWhen(true)] out string? text,
        [NotNullWhen(false)] out string? refusal)
    {
        return TryCall(RuntimeExports.FilterText, structure, string.Empty, out text, out refusal);
    }

    /// <summary>The cluster's file with <paramref name="edit"/>, the header's
    /// JSON, made to it: the edited text, everything the edit does not touch
    /// as it was, in <paramref name="edited"/>. False, with the refusal in
    /// <paramref name="refusal"/>, when the edit names what is not there, is
    /// not TOML, or would leave a node unable to read its slice.</summary>
    public bool TryEdit(
        string cluster,
        string edit,
        [NotNullWhen(true)] out string? edited,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(edit);

        return TryCall(RuntimeExports.ClusterEdit, cluster, edit, out edited, out refusal);
    }

    /// <summary>Each node's configuration document sliced from the cluster's
    /// file by the one slicing — or the one <paramref name="node"/> names —
    /// as <c>{"slices":[{"node","text"}]}</c>, in <paramref name="slices"/>.
    /// False, with the refusal, for a node's own document, a node the cluster
    /// does not declare, or a node that does not slice.</summary>
    public bool TrySlices(
        string cluster,
        string? node,
        [NotNullWhen(true)] out string? slices,
        [NotNullWhen(false)] out string? refusal)
    {
        return TryCall(
            RuntimeExports.ClusterSlices, cluster, node ?? string.Empty, out slices, out refusal);
    }

    /// <summary><paramref name="node"/>'s document sliced from the cluster's
    /// file <paramref name="cluster"/>, as the cluster <paramref name="name"/>
    /// where the environment names it, and signed by the cluster's authority
    /// kept in <paramref name="authority"/>, or where it names none in this
    /// account's own Xmip folder on this machine, never beside the cluster's
    /// file (ADR-0031, amendment 2026-11-25) — made there where none is kept
    /// — as <c>{"text","authority"}</c> in <paramref name="slice"/>: the file
    /// the node is given and the certificate it checks it by. False, with the
    /// refusal, as
    /// <see cref="TrySlices"/>, where the cluster has no name and no folder
    /// is named, or where the authority cannot be kept.</summary>
    public bool TrySignedSlice(
        string cluster,
        string node,
        string? name,
        string? authority,
        [NotNullWhen(true)] out string? slice,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(node);

        JsonObject argument = new()
        {
            ["node"] = node,
        };
        if (name is not null)
        {
            argument["name"] = name;
        }

        if (authority is not null)
        {
            argument["authority"] = authority;
        }

        return TryCall(
            RuntimeExports.ClusterSignedSlice,
            cluster,
            argument.ToJsonString(),
            out slice,
            out refusal);
    }

    // The header's one shape: OK with the answer; a refusal with its own
    // status and the runtime's words, MALFORMED for text that does not read
    // and NOT_FOUND for a file that is not there among them; the true length
    // in out_len whether or not it fit; sections 10, 20, 27 and 28. A refusal
    // is an expected outcome, so false; INTERNAL or PANIC, a defect, throws.
    internal static bool TryCall(
        RuntimeExports.TextAnswer export,
        string input,
        string argument,
        [NotNullWhen(true)] out string? answer,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(input);

        (XmipStatus status, string said) = NativeAnswer.Ask(
            (Export: export, Input: input, Argument: argument),
            Answer,
            static (state, into, out length) => state.Export(
                state.Input, state.Argument, into, (nuint)into.Length, out length),
            static (_, status, said) => (status, Encoding.UTF8.GetString(said)));

        if (status.IsTerminal)
        {
            throw new InvalidOperationException(
                $"the runtime answered a document with {status}: {said}");
        }

        if (status == XmipStatus.Ok)
        {
            answer = said;
            refusal = null;
            return true;
        }

        answer = null;
        refusal = NativeAnswer.Refused(status, said);
        return false;
    }

    // What the runtime wrote, answer or refusal alike: a call whose every
    // answer is words to show.
    internal static string Said(RuntimeExports.TextAnswer export, string input, string argument)
    {
        return TryCall(export, input, argument, out string? answer, out string? refusal)
            ? answer
            : refusal;
    }
}
