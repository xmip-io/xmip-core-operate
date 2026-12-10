namespace Xmip.Surface;

/// <summary>
/// How a node's slice stands after a save (<see cref="NodeDelivery"/>), one
/// of three. Xmip's own fixed answer, so a union: a switch over it names
/// every case.
/// </summary>
#pragma warning disable CA1815 // never compared: a delivery is read by its case, never matched
public readonly union SliceStanding(SliceShipped, SliceNotShipped, SliceRefused);
#pragma warning restore CA1815

/// <summary>Sliced and placed where the node reads it.</summary>
/// <param name="Path">The file its slice was written to.</param>
public sealed record SliceShipped(string Path);

/// <summary>Sliced and written, and not put on the node: no Xmip path
/// reaches it from here.</summary>
/// <param name="Path">The file its slice was written to.</param>
public sealed record SliceNotShipped(string Path);

/// <summary>The runtime would not slice it, or it could not be written;
/// nothing was.</summary>
public sealed record SliceRefused;
