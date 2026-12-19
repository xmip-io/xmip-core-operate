namespace Xmip.Surface;

/// <summary>One table of the file.</summary>
/// <param name="Section">The path an edit names it by: keys, and an entry of
/// a list by its name.</param>
/// <param name="Name">Its name.</param>
/// <param name="Scope">Whose it is: <c>cluster</c>, a node's name, a
/// binding's or a Xmip Application's.</param>
/// <param name="Fields">Its values as the file writes them.</param>
/// <param name="Problems">Why a Route entry does not read as a Xmip
/// Application; empty otherwise.</param>
/// <param name="Offered">What may be set on it, as the runtime offers it
/// (ADR-0064, amendment 2026-10-22).</param>
public sealed record ArtifactEntry(
    IReadOnlyList<string> Section,
    string Name,
    string Scope,
    IReadOnlyList<ArtifactField> Fields,
    IReadOnlyList<string> Problems,
    IReadOnlyList<OfferedKey> Offered)
{
    /// <summary>The central Party identities published by the runtime.</summary>
    public IReadOnlyList<PartyIdentityRecord> Identities { get; init; } = [];
}
