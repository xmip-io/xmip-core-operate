namespace Xmip.Surface;

/// <summary>
/// A wake-up notice, not operational data. Consumers reread the shared
/// surface after receiving it, so notices may be coalesced without losing the
/// current truth.
/// </summary>
public sealed record SurfaceChange(
    ulong Revision,
    SurfaceChangeKind Kind,
    DateTimeOffset Observed,
    string Source)
{
    /// <summary>Announce the view already available when a watch begins.</summary>
    public static SurfaceChange Initial(string source)
    {
        return Initial(source, TimeProvider.System);
    }

    /// <summary>Announce the view already available when a watch begins, at
    /// the moment <paramref name="clock"/> reads.</summary>
    public static SurfaceChange Initial(string source, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        return new SurfaceChange(0, SurfaceChangeKind.All, clock.GetUtcNow(), source);
    }
}
