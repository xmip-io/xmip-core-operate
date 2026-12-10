using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// What became of one node's slice when the cluster's <c>cluster.xmip</c> was
/// saved (ADR-0031, amendment 2026-10-05: <i>the cluster TOML file is
/// sliced into node TOML files and shipped to each node on save</i>): the
/// node, how it stands, and the sentence the page shows.
/// </summary>
/// <param name="Node">The node's key under <c>[nodes]</c>.</param>
/// <param name="Outcome">How it stands, and where its slice was written
/// when it was.</param>
/// <param name="Said">The sentence for a person: the runtime's refusal
/// where it refused.</param>
public sealed record NodeDelivery(string Node, SliceStanding Outcome, string Said)
{
    /// <summary>The word the page and the audit say it by.</summary>
    public string Word => Outcome switch
    {
        SliceShipped => "shipped",
        SliceNotShipped => "sliced, not shipped",
        SliceRefused => "refused",
        null => throw UnionDefault.Of<SliceStanding>(),
    };
}
