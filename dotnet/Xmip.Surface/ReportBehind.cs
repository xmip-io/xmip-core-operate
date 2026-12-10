namespace Xmip.Surface;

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
