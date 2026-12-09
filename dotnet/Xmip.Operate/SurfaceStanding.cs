namespace Xmip.Operate;

/// <summary>
/// How a surface the runtime opened stands, nothing asked of a node
/// (<c>xmip_surface_standing_v1</c>, section 28.2): whether its node
/// answered when last asked — a snapshot, whether its file is there — and
/// <paramref name="Reason"/> why not; whether it follows the cluster's view
/// its node gathers; and <paramref name="Declines"/>, why it declines every
/// act in the runtime's words — a snapshot's, which is never acted on —
/// empty where an act is asked at a node's door, which decides
/// (<c>operate::surface::OperatorSurface::declines</c>; ADR-0052, amendment
/// 2026-12-09).
/// </summary>
public sealed record SurfaceStanding(
    bool Connected, string Reason, bool Gathers, string Declines);
