using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// Every Report, listed, and one opened, for every .NET surface (ADR-0072,
/// amendment 2026-11-10): <c>xmip report</c>, <c>Get-XmipReport</c> and the
/// GUI's Reports view. The list, each entry's kind, what each opening finds
/// — a Report read or a Quest's probe, in one shape (amendment 2026-12-09)
/// — and every refusal are the runtime's (<c>xmip_operate.h</c> section 25,
/// <see cref="RuntimeReports"/>), and the runtime's are
/// <c>xmip-core-report</c>'s; this asks and reads the answer into records.
/// A Quest's last probe is read back from where the surface's own audit
/// records go (<see cref="ProgramAudit"/>), and each opening is recorded
/// there, under the surface's program, by the runtime.
/// </summary>
public static class ReportCatalog
{
    /// <summary>Every Report, each Quest with its last probe as the audit
    /// where <paramref name="audit"/>'s records go holds it.</summary>
    /// <exception cref="InvalidOperationException">The runtime is not loaded,
    /// is a remote build, or answered with a refusal, in its words.</exception>
    public static ReportListing List(ProgramAudit audit) =>
        TryList(Reports(), audit, out ReportListing? listing, out string? refusal)
            ? listing
            : throw new InvalidOperationException(refusal);

    /// <summary><see cref="List(ProgramAudit)"/> through
    /// <paramref name="reports"/>: true with the <paramref name="listing"/>;
    /// or false with the runtime's refusal, in its words, in
    /// <paramref name="refusal"/>.</summary>
    public static bool TryList(
        RuntimeReports reports,
        ProgramAudit audit,
        [NotNullWhen(true)] out ReportListing? listing,
        [NotNullWhen(false)] out string? refusal)
    {
        return TryAsked(reports, audit, null, out listing, out refusal);
    }

    /// <summary>The one Report named <paramref name="report"/>, exactly as
    /// the runtime opens it, listed alone with both kinds' words.</summary>
    /// <exception cref="InvalidOperationException">The runtime is not loaded,
    /// is a remote build, or refused, in its words: a name that is none is
    /// refused naming those there are.</exception>
    public static ReportListing Named(ProgramAudit audit, string report) =>
        TryNamed(Reports(), audit, report, out ReportListing? listing, out string? refusal)
            ? listing
            : throw new InvalidOperationException(refusal);

    /// <summary><see cref="Named(ProgramAudit, string)"/> through
    /// <paramref name="reports"/>: true with the <paramref name="listing"/>;
    /// or false with the runtime's refusal in <paramref name="refusal"/>, a
    /// name that is none refused naming those there are.</summary>
    public static bool TryNamed(
        RuntimeReports reports,
        ProgramAudit audit,
        string report,
        [NotNullWhen(true)] out ReportListing? listing,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(report);

        return TryAsked(reports, audit, report, out listing, out refusal);
    }

    // The runtime's section 25, which a remote build does not carry.
    private static RuntimeReports Reports()
    {
        return RuntimeLibrary.Section(static rules => rules.Reports, RuntimeReports.Entrypoints);
    }

    private static bool TryAsked(
        RuntimeReports reports,
        ProgramAudit audit,
        string? report,
        [NotNullWhen(true)] out ReportListing? listing,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(reports);
        ArgumentNullException.ThrowIfNull(audit);

        string arguments = JsonText.Document(writer =>
        {
            writer.WriteString("directory", audit.Directory ?? string.Empty);

            if (report is not null)
            {
                writer.WriteString("report", report);
            }
        });

        if (!reports.TryAsk("list", arguments, out string? answer, out refusal))
        {
            listing = null;
            return false;
        }

        listing = Listed(answer);
        return true;
    }

    /// <summary>The Report <paramref name="probe"/> names opened: it reads
    /// the configuration the probe gives, or its Quest probes it, and
    /// changes nothing, and the opening is audited under
    /// <paramref name="audit"/>'s program, where its records go.</summary>
    /// <exception cref="InvalidOperationException">The runtime is not
    /// loaded, is a remote build, or did not answer: its sentence, opening
    /// REFUSED or FAILED.</exception>
    public static ReportProbed Open(ReportProbe probe, ProgramAudit audit) =>
        TryOpen(Reports(), probe, audit, out ReportProbed? probed, out string? refusal)
            ? probed
            : throw new InvalidOperationException(refusal);

    /// <summary><see cref="Open(ReportProbe, ProgramAudit)"/> through
    /// <paramref name="reports"/>: true with what it found in
    /// <paramref name="probed"/>; or false with the runtime's sentence,
    /// opening REFUSED or FAILED, in <paramref name="refusal"/>.</summary>
    public static bool TryOpen(
        RuntimeReports reports,
        ReportProbe probe,
        ProgramAudit audit,
        [NotNullWhen(true)] out ReportProbed? probed,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(reports);
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(audit);

        string arguments = JsonText.Document(writer =>
        {
            writer.WriteString("report", probe.Report);
            writer.WriteString("configuration", probe.Configuration);
            writer.WriteString("program", audit.Program);
            writer.WriteString("directory", audit.Directory ?? string.Empty);
            Given(writer, "parameter", probe.Parameter);
            Given(writer, "row", probe.Row);
            Given(writer, "node", probe.Node);
            Given(writer, "publication", probe.Publication);
        });

        if (!reports.TryAsk("open", arguments, out string? answer, out refusal))
        {
            probed = null;
            return false;
        }

        probed = Probed(answer);
        return true;
    }

    /// <summary>The runtime's list, <paramref name="answer"/>, read.</summary>
    public static ReportListing Listed(string answer)
    {
        ListingAnswer? root = JsonSerializer.Deserialize(answer, SurfaceJson.Default.ListingAnswer);
        ReportKindWords[] kinds = All((root?.Kinds ?? []).Select(kind => new ReportKindWords(
            (ReportKind)kind.Kind, kind.Word ?? string.Empty, kind.Name ?? string.Empty,
            kind.Meaning ?? string.Empty)));

        return new ReportListing(
            kinds,
            All((root?.Reports ?? []).Select(entry => Entry(entry, kinds))),
            root?.Unread,
            answer);
    }

    /// <summary>The runtime's answer to an open, <paramref name="answer"/>,
    /// read: what it holds, and nothing it does not.</summary>
    public static ReportProbed Probed(string answer)
    {
        OpenAnswer? root = JsonSerializer.Deserialize(answer, SurfaceJson.Default.OpenAnswer);

        return new ReportProbed(
            root?.Report ?? string.Empty,
            root?.Parameter,
            root?.Title ?? string.Empty,
            root?.Node ?? string.Empty,
            root?.Row ?? string.Empty,
            root?.Detail ?? string.Empty,
            root?.Done ?? string.Empty,
            root?.TookMs ?? 0,
            All((root?.Tally ?? []).Select(count =>
                new ReportCount(count.State ?? string.Empty, (int)(count.Count ?? 0)))),
            All((root?.Rows ?? []).Select(row => new ReportRow(
                row.Name ?? string.Empty, row.Detail ?? string.Empty,
                row.State ?? string.Empty))),
            root?.Full is { } one ? Full(one) : null,
            answer)
        {
            Comparison = root?.Comparison
        };
    }

    private static ReportEntry Entry(ReportAnswer entry, IReadOnlyList<ReportKindWords> kinds)
    {
        ReportKind kind = (ReportKind)entry.Kind;
        ReportParameter? parameter = entry.Parameter is { } taken
            ? new ReportParameter(taken.Name ?? string.Empty, SurfaceJson.Words(taken.Choices))
            : null;

        return new ReportEntry(
            entry.Name ?? string.Empty,
            entry.Covers ?? string.Empty,
            kind,
            kinds.FirstOrDefault(words => words.Kind == kind)
                ?? throw new InvalidOperationException(
                    $"the runtime listed a Report of kind {(int)kind}, which it did not word"),
            entry.Available,
            entry.Expect,
            entry.ReadBy,
            parameter,
            entry.Row,
            SurfaceJson.Words(entry.Levels),
            entry.TookMs,
            DateTimeOffset.TryParse(
                entry.ProbedAt, CultureInfo.InvariantCulture, out DateTimeOffset at)
                ? at
                : null);
    }

    private static ReportFull Full(FullAnswer one)
    {
        return new ReportFull(
            one.Name ?? string.Empty,
            one.Detail ?? string.Empty,
            one.State ?? string.Empty,
            one.Says ?? string.Empty,
            All((one.Behind ?? []).Select(Behind)),
            All((one.Actions ?? []).Select(action => new ReportAction(
                action.Kind ?? string.Empty, action.Setting, action.Says ?? string.Empty))));
    }

    // One thing behind a finding: its kind, and every other member the
    // runtime said of it in its order, each as its text — what the members
    // are is the Report's, so they are read as they come.
    private static ReportBehind Behind(JsonElement behind)
    {
        if (behind.ValueKind != JsonValueKind.Object)
        {
            return new ReportBehind(string.Empty, []);
        }

        string kind = behind.TryGetProperty("kind", out JsonElement said)
            && said.ValueKind == JsonValueKind.String
                ? said.GetString() ?? string.Empty
                : string.Empty;

        return new ReportBehind(
            kind,
            All(behind.EnumerateObject()
                .Where(field => field.Name != "kind")
                .Select(field => KeyValuePair.Create(field.Name, field.Value.ToString()))));
    }

    // Every one, as an array: a list PowerShell indexes, as a collection
    // expression's own read-only list is not.
    private static T[] All<T>(IEnumerable<T> each)
    {
        return [.. each];
    }

    // An optional member, there only where it was given.
    private static void Given(Utf8JsonWriter writer, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            writer.WriteString(name, value);
        }
    }

    // Section 25's list as it crosses, read by Listed alone.
    internal sealed record ListingAnswer(
        KindAnswer[]? Kinds, ReportAnswer[]? Reports, string? Unread);

    internal sealed record KindAnswer(int Kind, string? Word, string? Name, string? Meaning);

    internal sealed record ReportAnswer(
        string? Name,
        string? Covers,
        int Kind,
        bool Available,
        string? Expect,
        string? ReadBy,
        ParameterAnswer? Parameter,
        string? Row,
        string?[]? Levels,
        long? TookMs,
        string? ProbedAt);

    internal sealed record ParameterAnswer(string? Name, string?[]? Choices);

    // Section 25's answer to an open, read by Probed alone; what is behind
    // a finding stays as the runtime wrote it (Behind).
    internal sealed record OpenAnswer(
        string? Report,
        string? Parameter,
        string? Title,
        string? Node,
        string? Row,
        string? Detail,
        string? Done,
        long? TookMs,
        CountAnswer[]? Tally,
        RowAnswer[]? Rows,
        FullAnswer? Full,
        ReportComparison? Comparison);

    internal sealed record CountAnswer(string? State, long? Count);

    internal sealed record RowAnswer(string? Name, string? Detail, string? State);

    internal sealed record FullAnswer(
        string? Name,
        string? Detail,
        string? State,
        string? Says,
        JsonElement[]? Behind,
        ActionAnswer[]? Actions);

    internal sealed record ActionAnswer(string? Kind, string? Setting, string? Says);
}
