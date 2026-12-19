using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The surfaces a face can hold at once, one per cluster. ADR-0052's
/// amendment of 2026-09-14 left *one page navigating between them* queued;
/// this is what a face navigates over. Each publication keeps its own
/// <see cref="IOperatorSurface"/> — a cluster is a whole scope tree with its
/// own root (ADR-0027) — and nothing here adds two of them together: a rollup
/// or a sum over several clusters would be a figure at a scope that is not in
/// any tree, which the amendment of 2026-09-19 forbids for the same reason it
/// forbids one for a pattern.
/// </summary>
/// <remarks>
/// A cluster is named once, when the set is opened, from what its publisher
/// says — <c>[run].cluster</c>, else the one first segment every published
/// scope shares. Kept, not re-read: a roll that ends leaves its file gone and
/// its publication empty, and a cluster that disappeared from the chooser
/// under the operator's hand would be worse than one that says it has stopped
/// publishing. Two surfaces naming one cluster are REFUSED, because
/// <c>Start-XmipTest</c> refuses a cluster already rolling (ADR-0052,
/// amendment 2026-09-19) and a face that showed two of them could not say
/// which it was showing. A surface that has published nothing when the set
/// is opened — a node, one per cluster, that has not answered yet — names
/// nothing and is refused with nothing; it is named by its first
/// publication, and kept from then on.
/// </remarks>
public sealed partial class ClusterSurfaces : IDisposable
{
    private readonly IOperatorSurface[] _surfaces;

    private readonly string[] _clusters;

    private string[] _configurationFiles = [];

    // Which clusters had published nothing when the set was opened — a node
    // not reached yet — each named by the first publication it says one in.
    private readonly bool[] _unnamed;

    private readonly Lock _naming = new();

    // Ends every follow this set started, when the set is disposed.
#pragma warning disable CA2213 // disposed by the work Dispose leaves, once every follow ended
    private readonly CancellationTokenSource _following = new();
#pragma warning restore CA2213

    // Set once disposed.
    private bool _disposed;

    // Each follow this set started, kept so the source is disposed only
    // once every one has ended (Drained).
    private Task[] _follows = [];

    private ClusterSurfaces(string[] clusters, IOperatorSurface[] surfaces)
    {
        _clusters = clusters;
        _surfaces = surfaces;
        _unnamed = [.. surfaces.Select((surface, at) => Silent(clusters[at], surface))];
    }

    /// <summary>Every cluster this face holds, in the order it was given
    /// them. A publication that names no cluster is an empty name, which only
    /// ever happens where there is one; so is a surface that has published
    /// nothing yet, until it does.</summary>
    public IReadOnlyList<string> Clusters => [.. Available().Select(entry => entry.Name)];

    /// <summary>How many clusters are held.</summary>
    public int Count => Available().Length;

    /// <summary>The selected cluster's published name and associated configuration file.</summary>
    public ClusterNamed Named(string? cluster)
    {
        Selection entry = Selected(cluster);
        PublishedNaming naming = entry.Surface.Naming();
        if (entry.File.Length > 0)
        {
            naming = naming with { File = entry.File };
        }
        return new ClusterNamed(entry.Name, naming);
    }

    /// <summary>Whether there is more than one held to move between — what a
    /// face asks before it draws a chooser at all.</summary>
    public bool Several => Count > 1;

    /// <summary>The first visible cluster, or an empty view after the last is closed.</summary>
    public IOperatorSurface First => Selected(null).Surface;

    /// <summary>Where the records come from, for a process that declares
    /// itself (ADR-0053) and for anything that wants one line.</summary>
    public string Source => Count > 1
        ? $"{Count} clusters — {string.Join(", ", Clusters)}"
        : First.Source;

    /// <summary>The work that disposes the follows' source once every
    /// follow has ended: complete when the set is disposed and drained.</summary>
    internal Task Drained { get; private set; } = Task.CompletedTask;

    /// <summary>One surface, held as a set of one. Every face reads a set, so
    /// a host over a single snapshot and a host over two are the same face.</summary>
    public static ClusterSurfaces Over(IOperatorSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);

        return new ClusterSurfaces([NameOf(surface)], [surface]);
    }

    /// <summary>
    /// A set over several surfaces, each named by its own publication.
    /// </summary>
    /// <exception cref="ArgumentException">No surface at all: a face with
    /// nothing to read is not a set, and whoever opened it says so instead.</exception>
    /// <exception cref="InvalidOperationException">Two of them name one
    /// cluster. The message begins REFUSED and names the cluster. A surface
    /// that has published nothing yet names none and is refused with
    /// nothing: it is named by its first publication.</exception>
    public static ClusterSurfaces Over(IEnumerable<IOperatorSurface> surfaces)
    {
        return TryOver(surfaces, out ClusterSurfaces? set, out string? refusal)
            ? set
            : throw new InvalidOperationException(refusal);
    }

    /// <summary>
    /// A set over several surfaces, each named by its own publication; false,
    /// with <paramref name="refusal"/> beginning REFUSED and naming the
    /// cluster, where two of them name one cluster. A surface that has
    /// published nothing yet names none and is refused with nothing: it is
    /// named by its first publication.
    /// </summary>
    /// <exception cref="ArgumentException">No surface at all: a face with
    /// nothing to read is not a set, and whoever opened it says so instead.</exception>
    public static bool TryOver(
        IEnumerable<IOperatorSurface> surfaces,
        [NotNullWhen(true)] out ClusterSurfaces? set,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(surfaces);

        IOperatorSurface[] held = [.. surfaces];

        if (held.Length == 0)
        {
            throw new ArgumentException(
                "REFUSED. A surface set names no surface at all.", nameof(surfaces));
        }

        string[] named = [.. held.Select(NameOf)];
        bool[] silent = [.. held.Select((surface, at) => Silent(named[at], surface))];

        for (int later = 1; later < named.Length; later++)
        {
            for (int first = 0; first < later; first++)
            {
                if (!silent[first] && !silent[later]
                    && string.Equals(named[first], named[later], StringComparison.Ordinal))
                {
                    set = null;
                    refusal = Twice(named[later], held[first], held[later]);
                    return false;
                }
            }
        }

        set = new ClusterSurfaces(named, held);
        refusal = null;
        return true;
    }

    /// <summary>
    /// What a surface's publisher calls its cluster: <c>[run].cluster</c>
    /// where it says one, else the one first segment every published scope
    /// shares, else nothing. Read from the publication and never from the file
    /// name — the surface is stated, and what it holds is its own to say
    /// (ADR-0052 clause 3).
    /// </summary>
    public static string NameOf(IOperatorSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);

        string said = surface.Run().Cluster;

        if (said.Length > 0)
        {
            return said;
        }

        // The first segments beneath the root, as the tree lists them.
        IReadOnlyList<string> roots = surface.Index().Nodes();

        return roots.Count == 1 ? roots[0] : string.Empty;
    }

    /// <summary>Whether this set holds a cluster by that name.</summary>
    public bool Holds(string? cluster)
    {
        return cluster is not null && Clusters.Contains(cluster, StringComparer.Ordinal);
    }

    /// <summary>
    /// The surface for one cluster: that one where it is held, else the
    /// first — a face that asked for a cluster this set does not hold sees
    /// the first rather than an error page, and <see cref="Showing"/> says
    /// which it got.
    /// </summary>
    public IOperatorSurface For(string? cluster)
    {
        return Selected(cluster).Surface;
    }

    /// <summary>
    /// Which cluster a face is on, having asked for this one: the name where
    /// it is held, the first otherwise. The name a chooser marks and a link
    /// carries — <see cref="For"/> answers with the same surface.
    /// </summary>
    public string Showing(string? cluster)
    {
        return Selected(cluster).Name;
    }

    /// <summary>
    /// Whether a cluster's publisher is still saying anything. A roll that
    /// ended leaves the name in the chooser and nothing behind it, and a face
    /// says that rather than dropping the cluster mid-click.
    /// </summary>
    public bool Publishing(string cluster)
    {
        return Available().Any(entry => entry.Name == cluster && entry.Surface.Index().Leaves > 0);
    }

    // The names held, each cluster that had published nothing when the set
    // was opened named by the first publication it says one in — a node the
    // host reached before it answered — and kept from then on. A name another
    // cluster holds already is not taken, so no face holds one twice.
    private string[] Named()
    {
        lock (_naming)
        {
            for (int at = 0; at < _unnamed.Length; at++)
            {
                if (!_unnamed[at] || _surfaces[at].Index().Leaves == 0)
                {
                    continue;
                }

                _unnamed[at] = false;
                string said = NameOf(_surfaces[at]);

                if (Array.IndexOf(_clusters, said) < 0)
                {
                    _clusters[at] = said;
                }
            }

            return _clusters;
        }
    }

    // Whether a surface named nothing because it has published nothing yet.
    private static bool Silent(string name, IOperatorSurface surface)
    {
        return name.Length == 0 && surface.Index().Leaves == 0;
    }

    /// <summary>
    /// Follow every surface held for as long as this set lives: each one's
    /// change feed is read to its end on a thread of its own, so a surface
    /// that reads a file reads each publication once, as it changes, and
    /// every question a face asks of it — a view's, a chooser's naming every
    /// cluster on every render — is answered from what was already read
    /// (<see cref="SnapshotOperator"/>). Until 2026-10-03 a render after a
    /// System Tests tick read every changed cluster's 2 MB snapshot itself.
    /// Returns this set.
    /// </summary>
    public ClusterSurfaces Follow()
    {
        // The token is taken here, never by the queued work, so no follow
        // reads the source after it is disposed.
        CancellationToken stop = _following.Token;

        _follows =
        [
            .. _follows,
            .. _surfaces.Select(surface => Task.Run(
                () => FollowingAsync(surface, stop), CancellationToken.None)),
        ];

        return this;
    }

    // A surface's change feed read to its end: a watch ends on its stop,
    // without an exception (IOperatorSurface.WatchAsync).
    private static async Task FollowingAsync(
        IOperatorSurface surface, CancellationToken cancellationToken)
    {
        await foreach (SurfaceChange _ in surface.WatchReadingsAsync(cancellationToken)
            .ConfigureAwait(false))
        {
            // Reading the feed is the point: the surface reads before it announces.
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Disposal a second time does nothing: a disposed source throws on
        // Cancel, and a surface is disposed once.
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        // Every follow ends on its stop; the source goes once they all have,
        // each follow's end observed, so nothing queued reads a disposed one.
        _following.Cancel();
        Drained = Task.WhenAll(_follows).ContinueWith(
            static (ended, source) =>
            {
                _ = ended.Exception;
                (source as CancellationTokenSource)?.Dispose();
            },
            _following,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

        foreach (IOperatorSurface surface in _ownsSources ? _surfaces : [])
        {
            (surface as IDisposable)?.Dispose();
        }
    }

    private static string Twice(string cluster, IOperatorSurface first, IOperatorSurface later)
    {
        string named = cluster.Length == 0 ? "no cluster" : $"cluster {cluster}";

        return $"REFUSED. Two surfaces name {named}: {first.Source} and {later.Source}. " +
            "A cluster rolls once (ADR-0052, amendment 2026-09-19).";
    }
}
