using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// One Report of the list. Its <paramref name="Kind"/> follows from what it
/// holds, never from its name, and <paramref name="Words"/> are the words a
/// surface shows it by, the list's own. An entry not
/// <paramref name="Available"/> yet is
/// listed and has nothing to open. A quick entry another reader presents
/// names that reader's entrypoint, <paramref name="ReadBy"/>, which each
/// surface opens at its own command for that reader; one the runtime opens
/// itself — a quick one it reads, or a Quest's — names its
/// <paramref name="Parameter"/>, what a row of its second level is called,
/// <paramref name="Row"/>, and its <paramref name="Levels"/>, and is
/// <see cref="Opens"/>; a Quest's names its last probe's
/// <paramref name="TookMilliseconds"/> and <paramref name="ProbedAt"/>, read
/// back from the audit the probe was recorded in (amendment 2026-12-09).
/// </summary>
/// <param name="Name">Its name, as it is opened by.</param>
/// <param name="Covers">What it covers, in a sentence.</param>
/// <param name="Kind">What it presents.</param>
/// <param name="Words">Its kind's words: the name <c>Report</c> or
/// <c>Probing report</c>, the word and the meaning, as the list gives
/// them.</param>
/// <param name="Available">Whether it is built; false says it is not yet
/// available.</param>
/// <param name="Expect">What to expect, in words: <c>last probe took 4
/// ms</c>, <c>not probed yet</c> or <c>not yet available</c>; null for a
/// quick entry available.</param>
/// <param name="ReadBy">The entrypoint of the reader that presents a quick
/// entry another reader presents; null otherwise.</param>
/// <param name="Parameter">What an entry the runtime opens is opened for;
/// null where it takes none.</param>
/// <param name="Row">What a row of its second level is called; null where
/// the runtime does not open it.</param>
/// <param name="Levels">Its levels, each said.</param>
/// <param name="TookMilliseconds">How long its last probe took.</param>
/// <param name="ProbedAt">When its last probe was.</param>
public sealed record ReportEntry(
    string Name,
    string Covers,
    ReportKind Kind,
    ReportKindWords Words,
    bool Available,
    string? Expect,
    string? ReadBy,
    ReportParameter? Parameter,
    string? Row,
    IReadOnlyList<string> Levels,
    long? TookMilliseconds,
    DateTimeOffset? ProbedAt)
{
    /// <summary>Whether the runtime opens it itself, read or probed: it is
    /// available and names what a row of it is called.</summary>
    public bool Opens => Available && Row is not null;
}
