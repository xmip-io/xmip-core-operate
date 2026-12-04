using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// One row of the scope tree as every surface shows it: the name, the mood,
/// the worst leaf beneath it — its scope, severity and evidence, so a Holding
/// row says why and where (ADR-0052 clause 2) — the six figures and the
/// pressure on what a node bounds beside them (ADR-0076 clause 5). The
/// <c>xmip</c> executable, the PowerShell module and the GUI read this one
/// shape; only the rendering differs.
/// </summary>
/// <param name="Name">What the row is called within its cluster
/// (<see cref="ScopeTree.Name"/>).</param>
/// <param name="Scope">The row's own scope.</param>
/// <param name="IsContainer">Whether anything is beneath it.</param>
/// <param name="Health">Its mood: a leaf's own, a container's rollup.</param>
/// <param name="Severity">The worst leaf's severity.</param>
/// <param name="Evidence">The worst leaf's evidence.</param>
/// <param name="Worst">The worst leaf's scope — the next place to drill to
/// the cause, the row itself for a leaf; null where nothing is recorded.
/// Until 2026-09-26 a row said the evidence and never whose it was, so an
/// operator read why and could not reach it.</param>
/// <param name="Figures">The six figures at the row, summed beneath it.</param>
/// <param name="Observed">When the newest of them was observed.</param>
/// <param name="FromTo">Where the work at the row came from and went, as the
/// runtime says it (<see cref="IOperatorSurface.FromTo"/>); null where the
/// row was built from health alone.</param>
public sealed record ScopeItem(
    string Name,
    string Scope,
    bool IsContainer,
    HealthState? Health,
    byte? Severity,
    string Evidence,
    string? Worst,
    Figures Figures,
    DateTimeOffset? Observed,
    Operate.FromTo? FromTo = null)
{
    /// <summary>Where the work at the row came from, in the runtime's words;
    /// empty where nothing is said: the From column.</summary>
    public string CameFrom => FromTo?.From ?? string.Empty;

    /// <summary>Where it went, in the runtime's words; empty where nothing is
    /// said: the To column.</summary>
    public string WentTo => FromTo?.To ?? string.Empty;

    /// <summary>What the node the row is is for, from the roles it declares
    /// (<see cref="English.Purpose(IEnumerable{string})"/>), one role per line,
    /// or its refusal where its declaration was refused; empty on every row
    /// that is not a node's own, <c>xmip:///&lt;cluster&gt;/node/&lt;name&gt;</c>
    /// exactly, and on a node's that declared nothing a surface can read
    /// (ADR-0056, amendment 2026-11-13).</summary>
    public string Purpose { get; init; } = string.Empty;

    /// <summary>The pressure on what a node bounds at the row, rolled up
    /// beneath it (<see cref="IOperatorSurface.Pressure"/>); nothing where
    /// the row was built from the index alone.</summary>
    public PressureFigures Pressure { get; init; } = PressureFigures.None(string.Empty);

    /// <summary>
    /// <paramref name="scope"/>'s row as <paramref name="index"/> holds it,
    /// with its <paramref name="figures"/>: its worst record's severity and
    /// evidence, and its mood the rollup where records lie beneath it, else
    /// that record's own — <c>operate::surface::ScopeItem::of</c>'s rule,
    /// answered by the runtime's tree (<c>xmip_scope_index_placed_v1</c>).
    /// </summary>
    public static ScopeItem From(ScopeIndex index, string scope, Figures figures)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(figures);

        ScopePlacement? placed = index.Placed(scope);
        HealthRecord? worst = index.Worst(scope);

        return new ScopeItem(
            scope == ScopeTree.Root ? "cluster" : ScopeTree.Name(scope),
            scope,
            placed?.IsContainer ?? false,
            placed?.RowMood,
            worst?.Severity,
            worst?.Evidence ?? string.Empty,
            worst?.Scope,
            figures,
            figures.Observed ?? worst?.Observed);
    }

    /// <summary>Read one row from a surface.</summary>
    public static ScopeItem Read(IOperatorSurface surface, string scope)
    {
        ArgumentNullException.ThrowIfNull(surface);

        return From(surface.Index(), scope, surface.Figures(scope)) with
        {
            FromTo = surface.FromTo(scope),
            Purpose = PurposeAt(surface, scope),
            Pressure = surface.Pressure(scope),
        };
    }

    /// <summary>Read the direct children of a scope, one row each, worst
    /// first.</summary>
    public static IReadOnlyList<ScopeItem> Children(IOperatorSurface surface, string scope)
    {
        ArgumentNullException.ThrowIfNull(surface);

        ScopeIndex index = surface.Index();

        return
        [
            .. index.Branches(scope).Select(branch => From(
                index, branch.Scope, surface.Figures(branch.Scope)) with
            {
                FromTo = surface.FromTo(branch.Scope),
                Purpose = PurposeAt(surface, branch.Scope),
                Pressure = surface.Pressure(branch.Scope),
            }),
        ];
    }

    // What the node at a node's own scope is for, by what the surface says it
    // declares — published, else what [run] started it with
    // (NodeCapability.Purpose); empty for any other scope.
    private static string PurposeAt(IOperatorSurface surface, string scope)
    {
        string node = ScopeTree.Node(scope);

        return node.Length == 0 || ScopeTree.NodeScope(scope) != scope
            ? string.Empty
            : surface.Capability(node).Purpose();
    }

    /// <summary>
    /// The rows a selection names, as every surface answers <c>show</c>:
    /// one per scope that <see cref="Exists"/>, and — where a wildcard named
    /// several — worst first, each standing as its worst leaf's mood and
    /// severity under its own scope, as a level of the tree reads. A literal
    /// scope is its one row, or none. Until 2026-09-27 the cmdlet filtered and
    /// ordered its rows and the command line did neither.
    /// </summary>
    public static IReadOnlyList<ScopeItem> Selected(
        IOperatorSurface surface, ScopeSelection chosen)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(chosen);

        ScopeItem[] rows = [.. chosen.Scopes.Select(surface.Describe).Where(row => row.Exists)];

        if (!chosen.Patterned || rows.Length < 2)
        {
            return rows;
        }

        ScopeIndex index = surface.Index();

        return ScopeTree.WorstFirst(rows, row => Standing(index, row));
    }

    /// <summary>What the row's mood means, in one sentence
    /// (<see cref="English.Meaning(HealthState?)"/>): the tooltip a surface
    /// gives the mood beside <see cref="Evidence"/>, and the line a text
    /// surface prints beside it; empty where no health was recorded.</summary>
    public string MoodMeaning => English.Meaning(Health);

    /// <summary>Whether the row needs the operator: its mood is not Fine.</summary>
    public bool Troubled => Health is { } mood && mood != HealthState.Fine;

    /// <summary>Whether the scope is there at all: something recorded health
    /// at or beneath it, or it has a figure or a pressure figure. A scope with
    /// none is nothing the surface holds, and every surface says so the same
    /// way (<see cref="English.NothingAt"/>).</summary>
    public bool Exists => Health is not null || Figures.HasValues || Pressure.HasValues;

    // A row as it stands in the worst-first order: its worst leaf's mood and
    // severity under its own scope, as a branch of the tree stands.
    private static HealthRecord Standing(ScopeIndex index, ScopeItem row)
    {
        HealthRecord? worst = index.Worst(row.Scope);

        return new HealthRecord(
            row.Scope,
            worst?.State ?? HealthState.Fine,
            worst?.Severity ?? 0,
            string.Empty,
            default);
    }
}
