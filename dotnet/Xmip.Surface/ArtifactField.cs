namespace Xmip.Surface;

/// <summary>One value of an entry.</summary>
/// <param name="Key">Its key within the entry: one key, or a sub-table's
/// path to it.</param>
/// <param name="Value">The value in TOML, as the file writes it.</param>
/// <param name="Kind">The runtime's word: <c>text</c>, <c>integer</c>,
/// <c>float</c>, <c>boolean</c>, <c>date</c> or <c>array</c>.</param>
public sealed record ArtifactField(IReadOnlyList<string> Key, string Value, string Kind)
{
    /// <summary>What its key means, as the key's declaration says and as
    /// an offered key's <see cref="OfferedKey.Meaning"/> does, the tooltip
    /// a surface gives it; empty where nothing says, and on a value a
    /// surface sends.</summary>
    public string Meaning { get; init; } = string.Empty;
}
