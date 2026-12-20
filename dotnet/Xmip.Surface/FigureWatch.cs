namespace Xmip.Surface;

/// <summary>
/// What one reader has seen a scope's figures do: the last publication it
/// read and when, so the next has an interval to divide by, and the rate it
/// gave, so a surface can say whether the rate is climbing. The one place a
/// face remembers figures between two reads; <see cref="FigureFlow.Between"/>
/// is the one calculation. Until 2026-09-27 the prompt kept its own last value
/// and clock and the board another, with a delta of its own.
/// </summary>
/// <remarks>
/// A read of the same publication again — the board redraws when the operator
/// drills, not only when the publisher publishes — is no interval: the flow is
/// the one that publication gave. The publication is told by the change feed's
/// <see cref="ScopeIndex.Revision"/>; a surface with no feed numbers every
/// publication 0, and then every read is taken as a new one, which is what a
/// reader that reads only on a notice needs. The clock is the reader's: a
/// published snapshot carries no observation time for its counts.
/// </remarks>
public sealed class FigureWatch
{
    private Dictionary<string, Figures>? _parts;

    /// <summary>The figures behind the last rate, for the matching tooltip.</summary>
    public Figures? Current { get; private set; }

    private DateTimeOffset _seenAt;
    private ulong _revision;
    private FigureFlow? _known;

    /// <summary>What the last publication read gave:
    /// <see cref="FigureFlow.Unknown"/> before there were two.</summary>
    public FigureFlow Flow { get; private set; } = FigureFlow.Unknown;

    /// <summary>The last known rate before <see cref="Flow"/>, which says
    /// whether the rate is climbing or falling; null before there was one. A
    /// publication that gave no rate leaves the one before in place.</summary>
    public FigureFlow? Before { get; private set; }

    /// <summary>Read one publication's figures, observed at
    /// <paramref name="at"/>, and answer what they are moving.</summary>
    public FigureFlow See(Figures now, DateTimeOffset at, ulong publication = 0)
    {
        ArgumentNullException.ThrowIfNull(now);

        if (Current is not null && publication != 0 && publication == _revision)
        {
            return Flow;
        }

        _parts = null;
        return Remember(now, Current, at, publication);
    }

    /// <summary>Observe the message path, keeping each stage's contributors separate.</summary>
    public FigureFlow SeeMessagePath(
        IOperatorSurface surface, ScopeIndex index, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(index);
        return SeeGroup(surface.Root(), Figures.PathParts(surface, index),
            at, index.Revision);
    }

    /// <summary>Compare the cluster by publisher, or a single scope by its node lifetime.</summary>
    public FigureFlow SeeScope(ScopeIndex index, string scope, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(index);
        return ScopeTree.NodeScope(scope).Length == 0
            ? SeeGroup(scope, Figures.Publishers(index, scope), at, index.Revision)
            : See(Figures.PublishedAt(index, scope), at, index.Revision);
    }

    /// <summary>Compare each counter only across the same contributing scopes.
    /// A missing, returning or reset counter needs a fresh baseline.</summary>
    public FigureFlow SeeGroup(
        string scope, IEnumerable<Figures> parts, DateTimeOffset at, ulong publication = 0)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (_parts is not null && publication != 0 && publication == _revision)
        {
            return Flow;
        }

        Dictionary<string, Figures> current =
            parts.ToDictionary(part => part.Scope, StringComparer.Ordinal);
        Figures sum = Figures.Sum(scope, current.Values);
        Figures? prior = Current;
        Dictionary<string, Figures>? previous = _parts;
        _parts = current;
        if (previous is null || prior is null || prior.Scope != scope)
        {
            return Remember(sum, null, at, publication);
        }

        bool Comparable(Func<Figures, ulong?> counter)
        {
            foreach ((string key, Figures part) in previous)
            {
                if (counter(part) is { } old && (!current.TryGetValue(key, out Figures? next)
                    || part.PublisherStartedNs != next.PublisherStartedNs
                    || counter(next) is not { } value || value < old))
                {
                    return false;
                }
            }

            foreach ((string key, Figures part) in current)
            {
                if (counter(part) is not null && (!previous.TryGetValue(key, out Figures? old)
                    || counter(old) is null))
                {
                    return false;
                }
            }
            return true;
        }

        return Remember(sum, prior with
        {
            Streams = Comparable(f => f.Streams) ? prior.Streams : null,
            Messages = Comparable(f => f.Messages) ? prior.Messages : null,
            Journeys = Comparable(f => f.Journeys) ? prior.Journeys : null,
            Bytes = Comparable(f => f.Bytes) ? prior.Bytes : null,
            Failed = Comparable(f => f.Failed) ? prior.Failed : null,
            RetryAttempts = Comparable(f => f.RetryAttempts) ? prior.RetryAttempts : null,
            RetrySuccesses = Comparable(f => f.RetrySuccesses) ? prior.RetrySuccesses : null,
        }, at, publication);
    }

    private FigureFlow Remember(
        Figures now, Figures? prior, DateTimeOffset at, ulong publication)
    {
        FigureFlow flow = FigureFlow.Between(
            now, prior, prior is null ? TimeSpan.Zero : at - _seenAt);

        Before = _known;
        Flow = flow;
        _known = flow.Known ? flow : _known;
        Current = now;
        _seenAt = at;
        _revision = publication;

        return flow;
    }
}
