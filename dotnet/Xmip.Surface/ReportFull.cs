namespace Xmip.Surface;

/// <summary>One row in full: its detail and state, what was found
/// (<paramref name="Says"/>), what is <paramref name="Behind"/> it, and the
/// <paramref name="Actions"/> that close it.</summary>
public sealed record ReportFull(
    string Name,
    string Detail,
    string State,
    string Says,
    IReadOnlyList<ReportBehind> Behind,
    IReadOnlyList<ReportAction> Actions);
