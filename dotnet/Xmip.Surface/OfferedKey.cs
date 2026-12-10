namespace Xmip.Surface;

/// <summary>A key the runtime offers to set on an entry.</summary>
/// <param name="Key">The key.</param>
/// <param name="Kind">Its kind, in the runtime's word.</param>
/// <param name="Required">Whether the entry is refused without it.</param>
/// <param name="Choices">The words or names its value may take; empty where
/// any value of its kind may.</param>
/// <param name="Elements">For an array of unnamed tables, such as a Party's
/// identities: the keys one element holds.</param>
public sealed record OfferedKey(
    string Key,
    string Kind,
    bool Required,
    IReadOnlyList<string> Choices,
    IReadOnlyList<OfferedKey> Elements)
{
    /// <summary>What the key means, as its declaration says — a designed
    /// Port's or Location's switch, a Location's key, a <c>[tuning]</c>
    /// key — the tooltip a surface gives it; empty where nothing
    /// says.</summary>
    public string Meaning { get; init; } = string.Empty;
}
