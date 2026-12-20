using System.Diagnostics.CodeAnalysis;
using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// What a scope is moving now: cumulative figures as a rate per second, between two
/// publications a reader saw. The owner, 2026-09-20: *the
/// CLI/PowerShell status number does not mean anything over time. There has to
/// be a logical cap on summarizing the R, P, S, T and F numbers.* A total is
/// bounded by uptime and says nothing an operator can act on; a rate is bounded
/// by throughput, and it can say <c>0/s</c> — stalled — which a rising total
/// can never say.
/// </summary>
/// <remarks>
/// Here rather than in a face, so that every surface reads one rate instead of
/// computing its own (ADR-0052 clause 1). The board already said a rate in
/// words — <see cref="English.Flow"/>, *+412 last round · 240/s* — and the
/// prompt was the surface still saying a total.
/// <para>
/// A figure whose rate is not known is null, which every surface already shows
/// as absent rather than as zero: one publication is no interval, and *not
/// known yet* is not *stalled*. A figure that fell since the last publication
/// is not known either — a counter only falls where its publisher started over,
/// and two publications of two different runs are not an interval.
/// </para>
/// <para>
/// Retry backlog is a current queue depth, available on <see cref="Figures.Retrying"/>.
/// It has no rate. Failed remains a cumulative counter.
/// </para>
/// </remarks>
public sealed record FigureFlow(
    double? Streams,
    double? Journeys,
    double? Messages,
    // Reserved for callers of the original positional constructor.
    double? Retrying = null,
    double? Failed = null,
    double? Bytes = null)
{
    /// <summary>No interval, so no rate: what a reader has after one
    /// publication, and what a publisher that says no figures gives.</summary>
    public static FigureFlow Unknown { get; } = new(null, null, null);

    /// <summary>Repeated send passes per second.</summary>
    public double? RetryAttempts { get; init; }

    /// <summary>Successful repeated send passes per second.</summary>
    public double? RetrySuccesses { get; init; }

    /// <summary>Whether any of the rates is known.</summary>
    public bool Known => Streams is not null
        || Journeys is not null
        || Messages is not null
        || RetryAttempts is not null || RetrySuccesses is not null
        || Failed is not null
        || Bytes is not null;

    /// <summary>The rate of one counted kind, as <see cref="Figures.Of"/>
    /// answers the figure. The pressure on
    /// what a node bounds is a level (<see cref="PressureFigures"/>), not a rate: null.</summary>
    [SuppressMessage("Style", "IDE0072:Add missing cases",
        Justification = "Counted holds the pressure kinds too, none of them a rate.")]
    public double? Of(Counted counted)
    {
        return counted switch
        {
            Counted.Streams => Streams,
            Counted.Journeys => Journeys,
            Counted.Messages => Messages,
            Counted.Retrying => null,
            Counted.RetryAttempts => RetryAttempts,
            Counted.RetrySuccesses => RetrySuccesses,
            Counted.Failed => Failed,
            Counted.Bytes => Bytes,
            _ => null,
        };
    }

    /// <summary>
    /// The rate between two publications, over the time between them.
    /// <see cref="Unknown"/> where there is no interval to divide by.
    /// </summary>
    public static FigureFlow Between(Figures now, Figures? before, TimeSpan over)
    {
        ArgumentNullException.ThrowIfNull(now);

        if (before is null || over <= TimeSpan.Zero || before.Scope != now.Scope
            || before.PublisherStartedNs != now.PublisherStartedNs)
        {
            return Unknown;
        }

        double seconds = over.TotalSeconds;

        return new FigureFlow(
            Rate(now.Streams, before.Streams, seconds),
            Rate(now.Journeys, before.Journeys, seconds),
            Rate(now.Messages, before.Messages, seconds),
            null,
            Rate(now.Failed, before.Failed, seconds),
            Rate(now.Bytes, before.Bytes, seconds))
        {
            RetryAttempts = Rate(now.RetryAttempts, before.RetryAttempts, seconds),
            RetrySuccesses = Rate(now.RetrySuccesses, before.RetrySuccesses, seconds),
        };
    }

    // A figure neither publication carries has no rate; nor has one that fell,
    // which is a publisher that started over rather than work undone.
    private static double? Rate(ulong? now, ulong? before, double seconds)
    {
        return now is { } count && before is { } then && count >= then
            ? (count - then) / seconds
            : null;
    }
}
