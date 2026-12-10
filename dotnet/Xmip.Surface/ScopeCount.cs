using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>A count at a scope, as a publication states it: the sum beneath
/// the scope is the <see cref="ScopeIndex"/>'s to compute.</summary>
/// <param name="Scope">The scope it is counted at.</param>
/// <param name="Counted">What it counts.</param>
/// <param name="Value">How many.</param>
/// <param name="Observed">When it was counted, where the publication says.</param>
public sealed record ScopeCount(
    string Scope, Counted Counted, ulong Value, DateTimeOffset? Observed);
