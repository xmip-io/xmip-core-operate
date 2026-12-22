namespace Xmip.Surface;

/// <summary>Selected cluster dependency evidence as returned by the shared report.</summary>
public sealed record DependencyPlacement(
    string Node,
    string Required,
    string Installed,
    long? ObservedUnixNanos,
    string Status,
    ulong? Attempts,
    ulong? Refused);
