namespace Xmip.Surface;

/// <summary>
/// Every Report, as the runtime lists them (<c>xmip_operate.h</c> section
/// 25; ADR-0072, amendment 2026-11-10): one list, each entry saying whether
/// it is quick — it presents data that already exists — or takes longer —
/// it presents what a Quest probes first. The list, the kinds and every word
/// are <c>xmip-core-report</c>'s; this holds them for every .NET surface,
/// read by <see cref="ReportCatalog"/>.
/// </summary>
/// <param name="Kinds">Both kinds, each with the words a surface shows it
/// by.</param>
/// <param name="Entries">Every Report, in the order the list shows them; or
/// the one asked for by its name.</param>
/// <param name="Unread">Why each Quest's last probe could not be read, the
/// runtime's sentence opening FAILED, where it could not; every Report is
/// listed all the same.</param>
/// <param name="Json">The runtime's answer whole, for a program.</param>
public sealed record ReportListing(
    IReadOnlyList<ReportKindWords> Kinds,
    IReadOnlyList<ReportEntry> Entries,
    string? Unread,
    string Json);
