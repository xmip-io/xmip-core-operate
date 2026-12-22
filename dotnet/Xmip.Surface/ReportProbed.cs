namespace Xmip.Surface;

/// <summary>
/// A Report opened: what it read, or its Quest probed, and found, at its
/// levels, in the one shape every opened Report answers in (ADR-0072 and its
/// amendments 2026-11-10 and 2026-12-09). The Regulation Report's three: the
/// regulation with its tally, a row per requirement, and, where a row was
/// named, one requirement in full; the Parties Report's a Party per row.
/// Every state, kind and word is the runtime's, and so is what a row and its
/// detail are called and what opening it did; nothing here keeps a list of
/// them. What a Report does not answer is left empty, never made up: no
/// title, no tally, no row.
/// </summary>
/// <param name="Report">The Report opened.</param>
/// <param name="Parameter">The choice it was opened for, <c>GDPR</c>; null
/// where it takes none.</param>
/// <param name="Title">What was opened, said; empty where the Report says
/// nothing of it.</param>
/// <param name="Node">The node whose configuration was opened.</param>
/// <param name="Row">What one row is called: <c>requirement</c>,
/// <c>Party</c>.</param>
/// <param name="Detail">What a row's detail is called:
/// <c>citation</c>.</param>
/// <param name="Done">What opening it did, the kind's word: <c>read</c> or
/// <c>probed</c>.</param>
/// <param name="TookMilliseconds">How long opening it took.</param>
/// <param name="Tally">How many rows are in each state, each state in the
/// runtime's words and order; empty where the Report tallies none.</param>
/// <param name="Rows">A row per thing it presents, each with its detail and
/// state.</param>
/// <param name="Full">The row named, in full; null where none was.</param>
/// <param name="Json">The runtime's answer whole, for a program.</param>
public sealed record ReportProbed(
    string Report,
    string? Parameter,
    string Title,
    string Node,
    string Row,
    string Detail,
    string Done,
    long TookMilliseconds,
    IReadOnlyList<ReportCount> Tally,
    IReadOnlyList<ReportRow> Rows,
    ReportFull? Full,
    string Json)
{
    /// <summary>Present when the report provides an integration dependency graph.</summary>
    public ReportComparison? Comparison { get; init; }
}
