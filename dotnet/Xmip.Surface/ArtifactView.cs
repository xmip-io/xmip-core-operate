namespace Xmip.Surface;

/// <summary>One artifact kind and the entries the file holds of it.</summary>
/// <param name="Kind">The runtime's word: <c>cluster</c>, <c>node</c>,
/// <c>receive-port</c>, … <c>process</c>.</param>
/// <param name="Title">As a person reads it.</param>
/// <param name="Note">What the runtime says of the kind, if anything.</param>
/// <param name="Entries">The tables the file holds of it.</param>
/// <param name="Places">Where a new entry of it may be added.</param>
public sealed record ArtifactView(
    string Kind,
    string Title,
    string? Note,
    IReadOnlyList<ArtifactEntry> Entries,
    IReadOnlyList<ArtifactPlace> Places);
