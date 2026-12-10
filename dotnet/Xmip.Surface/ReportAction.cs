namespace Xmip.Surface;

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
