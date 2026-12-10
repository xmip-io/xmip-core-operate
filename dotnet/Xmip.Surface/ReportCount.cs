using System.Globalization;

namespace Xmip.Surface;

/// <summary>How many rows of a probed Report are in one
/// <paramref name="State"/>, the runtime's words for it — evidence, gap,
/// not applicable: its <paramref name="Count"/>.</summary>
public sealed record ReportCount(string State, int Count)
{
    /// <summary>The state and its count: <c>gap 8</c>.</summary>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{State} {Count}");
    }
}
