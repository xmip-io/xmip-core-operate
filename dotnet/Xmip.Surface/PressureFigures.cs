using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// The pressure on what a node bounds at a scope (ADR-0076 clauses 1 and 5):
/// threads, places and bytes held against their bounds, what waits and how
/// long, how long the storage takes to sync and the room left on it. Levels,
/// not counts: beneath a scope a count is summed, a time is the longest and
/// room the least, as <c>observe::Counted::rollup</c> says, rolled up by the
/// runtime's tree. Said beside the six <see cref="Figures"/>, a figure the
/// publisher did not publish is absent, never a zero.
/// </summary>
/// <param name="Scope">The scope the figures are at.</param>
/// <param name="Values">Each of <see cref="Kinds"/>' figure, in that order,
/// null where none was published.</param>
public sealed record PressureFigures(string Scope, IReadOnlyList<ulong?> Values)
{
    /// <summary>The pressure kinds, in the order the header numbers them and
    /// every surface says them: <see cref="Counted.Threads"/> to
    /// <see cref="Counted.RoomBytes"/>, as the header bounds them; a kind
    /// numbered after them, such as <see cref="Counted.LatencyUs"/>, is no
    /// pressure.</summary>
    public static IReadOnlyList<Counted> Kinds => s_order;

    private static readonly Counted[] s_order =
    [
        .. Enum.GetValues<Counted>()
            .Where(kind => kind is >= Counted.Threads and <= Counted.RoomBytes),
    ];

    /// <summary>Nothing published at a scope.</summary>
    public static PressureFigures None(string scope)
    {
        return new PressureFigures(scope, Array.AsReadOnly(new ulong?[s_order.Length]));
    }

    /// <summary>Read the pressure at a scope from a surface, each kind as its
    /// measurement says it, rolled up beneath the scope as the kind
    /// reads.</summary>
    public static PressureFigures Read(IOperatorSurface surface, string scope)
    {
        ArgumentNullException.ThrowIfNull(surface);

        ulong?[] values = [.. Kinds.Select(kind => surface.Measure(scope, kind)?.Value)];

        return new PressureFigures(scope, Array.AsReadOnly(values));
    }

    /// <summary>The figure of one pressure kind; null where it was not
    /// published or the kind is no pressure.</summary>
    public ulong? Of(Counted counted)
    {
        int at = Array.IndexOf(s_order, counted);

        return at < 0 ? null : Values[at];
    }

    /// <summary>Each figure the publisher supplied, in <see cref="Kinds"/>
    /// order: what a surface shows, each with its meaning as its tooltip. A
    /// public collection, so PowerShell indexes it as C# does: the compiler's
    /// own list behind a collection expression is internal, and an index
    /// into it there reads nothing.</summary>
    public IReadOnlyList<PressureFigure> Published
    {
        get
        {
            PressureFigure[] published =
            [
                .. Kinds.Zip(Values)
                    .Where(pair => pair.Second.HasValue)
                    .Select(pair => new PressureFigure(pair.First, pair.Second ?? 0)),
            ];

            return Array.AsReadOnly(published);
        }
    }

    /// <summary>Whether the publisher supplied at least one figure.</summary>
    public bool HasValues => Values.Any(value => value.HasValue);

    /// <summary>Equal where the scope and every figure are.</summary>
    public bool Equals(PressureFigures? other)
    {
        return other is not null && Scope == other.Scope && Values.SequenceEqual(other.Values);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Scope);
        foreach (ulong? value in Values)
        {
            hash.Add(value);
        }

        return hash.ToHashCode();
    }
}
