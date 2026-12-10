using System.Text.Json;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// One node's configuration document, sliced from its cluster's
/// <c>cluster.xmip</c> by the one slicing (<c>xmip_cluster_slices_v1</c>,
/// <c>configure::slice</c>; ADR-0031, amendments 2026-10-03 and
/// 2026-10-05). Nothing here takes the file apart.
/// </summary>
/// <param name="Node">The node's key under <c>[nodes]</c>.</param>
/// <param name="Text">Its document, as the slicing wrote it.</param>
public sealed record NodeSlice(string Node, string Text)
{
    /// <summary>Every node's slice of <paramref name="cluster"/>, or the one
    /// <paramref name="node"/> names. False, with the runtime's refusal in
    /// <paramref name="refusal"/>, for a node's own document, a node the
    /// cluster does not declare, or a node that does not slice.</summary>
    public static bool TrySlice(
        string cluster, string? node, out IReadOnlyList<NodeSlice> slices, out string refusal)
    {
        if (!RuntimeLibrary.TryGetDesign(out RuntimeDesign? design, out string? missing))
        {
            slices = [];
            refusal = missing;
            return false;
        }

        if (!design.TrySlices(cluster, node, out string? answer, out string? refused))
        {
            slices = [];
            refusal = refused;
            return false;
        }

        SlicesAnswer? sliced = JsonSerializer.Deserialize(answer, SurfaceJson.Default.SlicesAnswer);
        slices =
        [
            .. (sliced?.Slices ?? []).Select(slice =>
                new NodeSlice(slice.Node ?? string.Empty, slice.Text ?? string.Empty)),
        ];
        refusal = string.Empty;
        return true;
    }

    // The slicing's answer: each node's document.
    internal sealed record SlicesAnswer(SliceAnswer[]? Slices);

    // One node's document as the slicing wrote it.
    internal sealed record SliceAnswer(string? Node, string? Text);
}
