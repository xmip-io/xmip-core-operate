using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// One pressure figure a publisher published (<see cref="PressureFigures"/>),
/// carrying its word and its meaning: what a screen shows as the figure's
/// tooltip and a text surface beside it (ADR-0076 clause 5; ui-style
/// section 1), both the runtime's.
/// </summary>
/// <param name="Kind">The kind it counts.</param>
/// <param name="Value">Its figure.</param>
public sealed record PressureFigure(Counted Kind, ulong Value)
{
    /// <summary>The kind as the word the estate uses
    /// (<see cref="English.Kind(Counted)"/>).</summary>
    public string Word => English.Kind(Kind);

    /// <summary>The figure as a person reads it
    /// (<see cref="English.Figure"/>).</summary>
    public string Figure => English.Figure(Value);

    /// <summary>What the figure means, in one sentence
    /// (<see cref="English.Meaning(Counted)"/>).</summary>
    public string Meaning => English.Meaning(Kind);
}
