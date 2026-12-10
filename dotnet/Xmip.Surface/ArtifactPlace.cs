namespace Xmip.Surface;

/// <summary>A list a new entry may be added to.</summary>
/// <param name="Section">The list's path, its last key the list.</param>
/// <param name="Scope">Whose list it is.</param>
public sealed record ArtifactPlace(IReadOnlyList<string> Section, string Scope);
