using System.Diagnostics.CodeAnalysis;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The six measurements at a scope, said in the same order by every surface:
/// the four quantities ADR-0027 clause 5 keeps apart — Streams, Messages,
/// Journeys, bytes — and the two outcome counts its amendment of 2026-09-14
/// added, Retrying and Failed. A figure is null when the publisher has not
/// published it, and a surface shows that as absent rather than as zero.
/// </summary>
public sealed record Figures(
    string Scope,
    ulong? Streams,
    ulong? Messages,
    ulong? Journeys,
    ulong? Bytes,
    ulong? Retrying,
    ulong? Failed,
    DateTimeOffset? Observed)
{
    /// <summary>Start of the node counters, absent on legacy publications.</summary>
    public ulong? PublisherStartedNs { get; init; }

    /// <summary>Repeated Send passes attempted since startup.</summary>
    public ulong? RetryAttempts { get; init; }

    /// <summary>Repeated Send passes delivered since startup.</summary>
    public ulong? RetrySuccesses { get; init; }

    /// <summary>Longest current retry backoff observed in milliseconds.</summary>
    public ulong? RetryOldestMs { get; init; }

    // A previous native reader rejects unknown measurement numbers.
    private static readonly Lazy<bool> s_extended = new(
        () => RuntimeLibrary.Rules.CountedWord(Counted.PublisherStartedNs) is not null);

    /// <summary>Read all figures from the same immutable publication.</summary>
    public static Figures PublishedAt(ScopeIndex index, string scope)
    {
        ArgumentNullException.ThrowIfNull(index);
        Figures figures = index.Figures(scope);
        if (!s_extended.Value)
        {
            return figures;
        }

        string node = ScopeTree.NodeScope(scope);
        bool hasQueue = figures.Retrying.HasValue;
        return figures with
        {
            PublisherStartedNs = node.Length == 0 ? null
                : index.Measure(node, Counted.PublisherStartedNs)?.Value,
            RetryAttempts = hasQueue ? index.Measure(scope, Counted.RetryAttempts)?.Value : null,
            RetrySuccesses = hasQueue ? index.Measure(scope, Counted.RetrySuccesses)?.Value : null,
            RetryOldestMs = figures.Retrying > 0 ? Oldest(index, scope) : null,
        };
    }

    // A maximum across only the timed ports would understate a mixed backlog.
    private static ulong? Oldest(ScopeIndex index, string scope)
    {
        ulong? age = index.Measure(scope, Counted.RetryOldestMs)?.Value;
        if (age.HasValue)
        {
            foreach (string port in index.Configured("send"))
            {
                if (port != scope && ScopeTree.Beneath(port, scope)
                    && index.Figures(port).Retrying > 0
                    && index.Measure(port, Counted.RetryOldestMs) is null)
                {
                    return null;
                }
            }
        }

        return age;
    }

    // Root children are clusters. The publishers are below each cluster's
    // node branch. Older snapshots can put measurements directly on a cluster.
    internal static IEnumerable<Figures> Publishers(ScopeIndex index, string scope)
    {
        if (scope == ScopeTree.Root)
        {
            foreach (Branch cluster in index.Branches(scope))
            {
                foreach (Figures publisher in Publishers(index, cluster.Scope))
                {
                    yield return publisher;
                }
            }

            yield break;
        }

        IReadOnlyList<Branch> children = index.Branches(scope);
        if (children.Any(branch => ScopeTree.NodeScope(branch.Scope) == branch.Scope))
        {
            foreach (Branch node in children)
            {
                yield return PublishedAt(index, node.Scope);
            }
        }
        else if (children.Any(branch => branch.Scope == scope + "/node"))
        {
            foreach (Branch branch in children)
            {
                foreach (Figures publisher in Publishers(index, branch.Scope))
                {
                    yield return publisher;
                }
            }
        }
        else
        {
            yield return PublishedAt(index, scope);
        }
    }

    // Retain contributor identity until the watch has compared publications.
    // Every stage contributes payload, but only its declared counter counts.
    internal static IEnumerable<Figures> PathParts(IOperatorSurface surface, ScopeIndex index)
    {
        foreach (string stage in ScopeTree.Stages)
        {
            Counted kind = ScopeTree.CountedAt(stage);
            foreach (string scope in index.StageScopes(stage))
            {
                Figures part = PublishedAt(index, scope);
                yield return new Figures(scope,
                    kind == Counted.Streams ? part.Streams : null,
                    kind == Counted.Messages ? part.Messages : null,
                    kind == Counted.Journeys ? part.Journeys : null,
                    part.Bytes, null, null, null)
                { PublisherStartedNs = part.PublisherStartedNs };
            }
        }

        foreach (Figures publisher in Publishers(index, surface.Root()))
        {
            yield return publisher with
            {
                Streams = null,
                Messages = null,
                Journeys = null,
                Bytes = null,
            };
        }
    }

    /// <summary>Nothing published at a scope.</summary>
    public static Figures None(string scope)
    {
        return new Figures(scope, null, null, null, null, null, null, null);
    }

    /// <summary>Read the six figures for a scope from a surface, each kind as
    /// its measurement says it, summed as <see cref="Sum"/> sums.</summary>
    public static Figures Read(IOperatorSurface surface, string scope)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Figures[] each =
        [
            .. s_kinds.Select(counted => surface.Measure(scope, counted) is { } measured
                ? One(scope, counted, measured.Value, measured.Observed)
                : None(scope)),
        ];

        return Sum(scope, each);
    }

    /// <summary>
    /// Several scopes figures as one, under <paramref name="scope"/>: each
    /// figure the sum of the ones published, and absent where none of them
    /// published it — a figure nobody published does not become a zero by
    /// being added up; the newest observed wins.
    /// <c>operate::surface::Figures::sum</c>, called in the runtime
    /// (<c>xmip_figures_sum_v1</c>).
    /// </summary>
    public static Figures Sum(string scope, IEnumerable<Figures> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        Figures[] contributors = [.. parts];
        XmipFigures[] wire = [.. contributors.Select(Wire)];
        ulong? Total(Func<Figures, ulong?> counter)
        {
            ulong? total = null;
            foreach (Figures part in contributors)
            {
                if (counter(part) is { } value)
                {
                    ulong prior = total ?? 0;
                    total = prior > ulong.MaxValue - value ? ulong.MaxValue : prior + value;
                }
            }

            return total;
        }

        XmipFigures sum = RuntimeLibrary.Rules.ScopeIndexes.Sum(wire);
        byte published = sum.Published;

        return new Figures(
            scope,
            Published(published, 0, sum.Streams),
            Published(published, 1, sum.Messages),
            Published(published, 2, sum.Journeys),
            Published(published, 3, sum.Bytes),
            Published(published, 4, sum.Retrying),
            Published(published, 5, sum.Failed),
            sum.Observed != 0
                ? DateTimeOffset.UnixEpoch.AddTicks(sum.ObservedUnixNanos / 100)
                : null)
        {
            RetryAttempts = Total(part => part.RetryAttempts),
            RetrySuccesses = Total(part => part.RetrySuccesses),
            RetryOldestMs = contributors.Any(part =>
                part.Retrying > 0 && part.RetryOldestMs is null)
                ? null : contributors.Max(part => part.RetryOldestMs),
        };
    }

    /// <summary>The figure of one counted kind — what a stage counts is
    /// <see cref="ScopeTree.CountedAt"/>'s to say, and this answers it without
    /// a surface keeping its own kind-to-figure table. Null where it was not
    /// published, for a pressure kind (<see cref="PressureFigures.Of"/>), or
    /// for a value the runtime does not define.</summary>
    [SuppressMessage("Style", "IDE0072:Add missing cases",
        Justification = "Counted holds the pressure kinds too, none of them a figure.")]
    public ulong? Of(Counted counted)
    {
        return counted switch
        {
            Counted.Streams => Streams,
            Counted.Messages => Messages,
            Counted.Journeys => Journeys,
            Counted.Bytes => Bytes,
            Counted.Retrying => Retrying,
            Counted.RetryAttempts => RetryAttempts,
            Counted.RetrySuccesses => RetrySuccesses,
            Counted.RetryOldestMs => RetryOldestMs,
            Counted.PublisherStartedNs => PublisherStartedNs,
            Counted.Failed => Failed,
            _ => null,
        };
    }

    /// <summary>Whether the publisher supplied at least one figure.</summary>
    public bool HasValues =>
        Streams.HasValue || Messages.HasValue || Journeys.HasValue
        || Bytes.HasValue || Retrying.HasValue || Failed.HasValue;

    // Every counted kind, in the order the six figures are said and a
    // published mask numbers them.
    private static readonly Counted[] s_kinds =
    [
        Counted.Streams, Counted.Messages, Counted.Journeys,
        Counted.Bytes, Counted.Retrying, Counted.Failed,
    ];

    // One kind's figure at a scope, the rest unpublished.
    private static Figures One(string scope, Counted counted, ulong value, DateTimeOffset at)
    {
        return new Figures(
            scope,
            Only(Counted.Streams),
            Only(Counted.Messages),
            Only(Counted.Journeys),
            Only(Counted.Bytes),
            Only(Counted.Retrying),
            Only(Counted.Failed),
            at);

        ulong? Only(Counted kind) => kind == counted ? value : null;
    }

    // Figures as the header carries them: the published mask numbers the
    // six in the order they are said.
    private static XmipFigures Wire(Figures figures)
    {
        return new XmipFigures
        {
            Streams = figures.Streams ?? 0,
            Messages = figures.Messages ?? 0,
            Journeys = figures.Journeys ?? 0,
            Bytes = figures.Bytes ?? 0,
            Retrying = figures.Retrying ?? 0,
            Failed = figures.Failed ?? 0,
            Published = (byte)(Bit(figures.Streams, 0) | Bit(figures.Messages, 1)
                | Bit(figures.Journeys, 2) | Bit(figures.Bytes, 3)
                | Bit(figures.Retrying, 4) | Bit(figures.Failed, 5)),
            ObservedUnixNanos = figures.Observed is { } at ? RuntimeScopeIndexes.UnixNanos(at) : 0,
            Observed = (byte)(figures.Observed.HasValue ? 1 : 0),
        };
    }

    // The figure said kind-th where the mask publishes it, else null.
    private static ulong? Published(byte published, int kind, ulong value)
    {
        return (published & (1 << kind)) != 0 ? value : null;
    }

    // The mask's bit of the figure said kind-th where it is published.
    private static int Bit(ulong? value, int kind)
    {
        return value.HasValue ? 1 << kind : 0;
    }
}
