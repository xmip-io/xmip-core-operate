namespace Xmip.Surface;

/// <summary>Selected cluster dependency evidence as returned by the shared report.</summary>
public sealed record DependencyResource(
    string Kind,
    string Name,
    IReadOnlyList<string> UsedBy,
    IReadOnlyList<DependencyPlacement> Placements);
