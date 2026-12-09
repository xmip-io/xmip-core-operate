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
    string Json);

/// <summary>How many rows of a probed Report are in one
/// <paramref name="State"/>, the runtime's words for it — evidence, gap,
/// not applicable: its <paramref name="Count"/>.</summary>
public sealed record ReportCount(string State, int Count)
{
    /// <summary>The state and its count: <c>gap 8</c>.</summary>
    public override string ToString()
    {
        return $"{State} {Count.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
    }
}

/// <summary>One row of an opened Report's second level: its
/// <paramref name="Name"/> — a requirement, a Party — its
/// <paramref name="Detail"/> — a citation, when a certificate ends — and its
/// <paramref name="State"/>, the runtime's words.</summary>
public sealed record ReportRow(string Name, string Detail, string State);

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

/// <summary>One thing behind a finding: its <paramref name="Kind"/> —
/// <c>location</c>, <c>stream</c>, <c>setting</c>, <c>record</c>,
/// <c>figure</c> — and what the
/// runtime said of it, member by member, in its order.</summary>
public sealed record ReportBehind(
    string Kind, IReadOnlyList<KeyValuePair<string, string>> Fields)
{
    /// <summary>The kind and each member's value: <c>location: receive
    /// in</c>.</summary>
    public override string ToString()
    {
        return $"{Kind}: {string.Join(" ", Fields.Select(field => field.Value))}";
    }
}

/// <summary>One action that closes a finding: its <paramref name="Kind"/> —
/// <c>configure</c> or <c>outside</c> — the
/// <paramref name="Setting"/> it configures where it is one, and what it
/// <paramref name="Says"/>.</summary>
public sealed record ReportAction(string Kind, string? Setting, string Says)
{
    /// <summary>The kind, the setting where there is one, and what it
    /// says.</summary>
    public override string ToString()
    {
        return Setting is { } setting ? $"{Kind} {setting}: {Says}" : $"{Kind}: {Says}";
    }
}
