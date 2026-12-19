using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The surface a host reads is chosen in its configuration, never guessed
/// (ADR-0052 clause 3). In the host's <c>[Xmip]</c> table: <c>Surface</c> is
/// <c>"local"</c> — a node on this machine, at the local endpoint
/// <c>Local</c> names, followed over gRPC (ADR-0014, amendment 2026-10-13) —
/// <c>"snapshot"</c> — a file at <c>Snapshot</c> — or <c>"remote"</c> — a
/// node's operate listener at <c>Address</c>, followed over gRPC (ADR-0014,
/// amendment 2026-10-12), presenting and trusting what
/// <see cref="SecureSurface"/> reads from the same table (ADR-0063 clause 1).
/// Nothing is chosen by finding a file in a temp directory, and a
/// configuration that names none is refused rather than defaulted. The
/// runtime library, found by <see cref="RuntimeLibrary"/>'s rule, is what
/// every surface calls the runtime through — the gRPC client among it — and
/// chooses no surface. A host holding several clusters names one surface per
/// cluster, each of its own kind, under <c>Clusters</c> (<see cref="OpenAll"/>).
/// </summary>
public static partial class SurfaceChoice
{
    /// <summary>The key naming the surface.</summary>
    public const string SurfaceKey = Table + ":" + SurfaceLeaf;

    /// <summary>The word for the surface over a node on this machine.</summary>
    public const string Local = "local";

    /// <summary>The word for the surface over a published snapshot.</summary>
    public const string Snapshot = "snapshot";

    /// <summary>The key naming the node's operate address, <c>host:port</c>,
    /// when the surface is remote.</summary>
    public const string AddressKey = Table + ":" + AddressLeaf;

    /// <summary>The word for the surface over a node on another machine.</summary>
    public const string Remote = "remote";

    /// <summary>The key listing one surface per cluster, each a table of its
    /// own naming its <c>Surface</c> and the <c>Local</c>, <c>Address</c> or
    /// <c>Snapshot</c> that word reads: one cluster local at its monitoring
    /// node, another a snapshot — the one way a host names several. It wins
    /// over <c>Surface</c>: a line naming two clusters must not be quietly
    /// replaced by the one the shipped document names.</summary>
    public const string ClustersKey = Table + ":Clusters";

    // The host's table, and the keys every cluster's table shares with it.
    private const string Table = "Xmip";
    private const string SurfaceLeaf = "Surface";
    private const string SnapshotLeaf = "Snapshot";
    private const string LocalLeaf = "Local";
    private const string AddressLeaf = "Address";

    /// <summary>Open the surface the configuration names. Relative paths
    /// resolve against <paramref name="basePath"/>, the directory the
    /// configuration's paths are written from. A remote surface presents a
    /// key <paramref name="keeper"/> holds where one is given and the
    /// configuration names a certificate and no private key
    /// (<see cref="SecureSurface.Kept"/>).</summary>
    /// <exception cref="InvalidOperationException">The configuration names no
    /// surface, a surface this build does not know, or a snapshot with no
    /// path.</exception>
    public static IOperatorSurface Open(
        IConfiguration configuration, string basePath, IOperatorKeeper? keeper = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return Opened(
            static asked => asked.WriteString("asked", "host"), configuration, basePath, keeper);
    }

    // The one surface `asked` names over the document, refused in the
    // runtime's words; TryOpened says how.
    private static IOperatorSurface Opened(
        Action<Utf8JsonWriter> asked,
        IConfiguration document,
        string basePath,
        IOperatorKeeper? keeper)
    {
        return TryOpened(
            asked, document, basePath, keeper, out IOperatorSurface? surface, out string? refusal)
            ? surface
            : throw new InvalidOperationException(refusal);
    }

    // The one surface `asked` names over the document — the line's, [Xmip]
    // itself, or one cluster of its Clusters — decided by the runtime
    // (operate::surface::choice, section 28.2) and refused in the table's own
    // keys; opened here, where a keeper is .NET's to hold. What a remote
    // presents and trusts is the host's, read from the document: one host,
    // one identity.
    private static bool TryOpened(
        Action<Utf8JsonWriter> asked,
        IConfiguration document,
        string basePath,
        IOperatorKeeper? keeper,
        [NotNullWhen(true)] out IOperatorSurface? surface,
        [NotNullWhen(false)] out string? refusal)
    {
        surface = null;

        if (!RuntimeLibrary.TryGetRules(out RuntimeRules? rules, out refusal))
        {
            return false;
        }

        string question = JsonText.Document(writer =>
        {
            asked(writer);
            writer.WriteBoolean("kept", keeper is not null);
            writer.WriteString("base", basePath);
            SecureSurface.HostEnvironment(writer);
        });

        if (!rules.Surfaces.TryDecided(
            question, TableOf(document), out string? answer, out refusal))
        {
            return false;
        }

        ChoiceAnswer? choice = JsonSerializer.Deserialize(answer, SurfaceJson.Default.ChoiceAnswer);

        // A local surface naming no endpoint names no node, and says so on
        // every answer (LocalOperator.Unnamed), as a command naming none does.
        surface = choice?.Surface switch
        {
            Snapshot => new SnapshotOperator(choice?.Path ?? string.Empty),
            Local => new LocalOperator(choice?.Endpoint),
            _ => new RemoteOperator(
                choice?.Address ?? string.Empty, SecureSurface.Presented(choice, keeper)),
        };
        return true;
    }

    /// <summary>
    /// Every cluster the configuration names, as one set a face navigates
    /// (ADR-0052, amendments 2026-09-20 and 2026-11-13). <c>Clusters</c> names
    /// one surface per cluster, each of its own kind —
    /// <c>Clusters = [{ Surface = "local", Local = "xmip-&lt;node&gt;" },
    /// { Surface = "snapshot", Snapshot = "…" }]</c>, or
    /// <c>--Xmip:Clusters:0:Surface=local --Xmip:Clusters:0:Local=…</c> on a
    /// line — each opened by <see cref="Open"/>'s one rule; a document naming
    /// no <c>Clusters</c> names the one surface <see cref="Open"/> returns,
    /// held as a set of one, so a face reads the same shape whatever it was
    /// given. Several are followed for as long as the set lives
    /// (<see cref="ClusterSurfaces.Follow"/>): a face names every cluster on
    /// every render, and each publication is read once as it changes rather
    /// than by whichever render asks first. <paramref name="keeper"/> is as
    /// <see cref="Open"/> takes it.
    /// </summary>
    /// <exception cref="InvalidOperationException">What <see cref="Open"/>
    /// refuses, of any cluster, or two surfaces publishing one cluster; every
    /// surface opened before it is let go.</exception>
    public static ClusterSurfaces OpenAll(
        IConfiguration configuration, string basePath, IOperatorKeeper? keeper = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        IConfigurationSection[] clusters = Clusters(configuration);

        return clusters.Length == 0
            ? ClusterSurfaces.Over(Open(configuration, basePath, keeper))
                .WithConfigurationFiles(
                    [configuration[SliceDelivery.ClusterKey] ?? string.Empty], basePath)
                .Follow()
            : TryHeld(
                clusters.Length, configuration, basePath, keeper,
                out ClusterSurfaces? held, out string? refusal)
                ? held
                : throw new InvalidOperationException(refusal);
    }

    /// <summary>
    /// Where each cluster the configuration names is read, as its surface word
    /// says: the endpoint, the address or the snapshot each of its
    /// <c>Clusters</c> names, else the one <c>[Xmip]</c> itself names. Empty
    /// where it names none. What a host declares it reads (ADR-0053).
    /// </summary>
    public static IReadOnlyList<string> Places(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        IConfigurationSection[] clusters = Clusters(configuration);

        if (clusters.Length > 0)
        {
            return [.. clusters.Select(table => Place(table) ?? table.Path)];
        }

        string? one = Place(configuration.GetSection(Table));

        return string.IsNullOrWhiteSpace(one) ? [] : [one];
    }

    /// <summary>
    /// What a host declares it reads while it runs (ADR-0053): each place
    /// <see cref="Places"/> finds, joined; else the surface word; else the
    /// root of the scope tree. The one rule the web host and the desktop
    /// declare by, so the location <c>Get-XmipProcess</c> shows of either
    /// names what it opened (ADR-0028, amendment 2026-11-21).
    /// </summary>
    public static string Declared(IConfiguration configuration)
    {
        IReadOnlyList<string> places = Places(configuration);

        return places.Count > 0
            ? string.Join(", ", places)
            : configuration[SurfaceKey] ?? ScopeTree.Root;
    }

    // Where one table's surface reads, as its Surface word says; null where
    // the word names no surface or the table no place for it.
    private static string? Place(IConfigurationSection table)
    {
        string chosen = table[SurfaceLeaf]?.Trim() ?? string.Empty;

        return string.Equals(chosen, Local, StringComparison.OrdinalIgnoreCase)
            ? table[LocalLeaf]
            : string.Equals(chosen, Remote, StringComparison.OrdinalIgnoreCase)
                ? table[AddressLeaf]
                : string.Equals(chosen, Snapshot, StringComparison.OrdinalIgnoreCase)
                    ? table[SnapshotLeaf]
                    : null;
    }

    // Each of the document's clusters opened in turn and held as one set,
    // followed; where one is refused, or two name one cluster, every one
    // opened is let go.
    private static bool TryHeld(
        int clusters,
        IConfiguration document,
        string basePath,
        IOperatorKeeper? keeper,
        [NotNullWhen(true)] out ClusterSurfaces? held,
        [NotNullWhen(false)] out string? refusal)
    {
        List<IOperatorSurface> opened = [];
        held = null;

        try
        {
            for (int at = 0; at < clusters; at++)
            {
                int cluster = at;

                // Owned by opened, which the finally disposes unless held.
#pragma warning disable CA2000 // opened owns it from here
                if (!TryOpened(
                    writer => Cluster(writer, cluster),
                    document,
                    basePath,
                    keeper,
                    out IOperatorSurface? surface,
                    out refusal))
                {
                    return false;
                }

                opened.Add(surface);
#pragma warning restore CA2000
            }

            if (!ClusterSurfaces.TryOver(opened, out ClusterSurfaces? set, out refusal))
            {
                return false;
            }

            held = set.WithConfigurationFiles([.. Clusters(document)
                .Select(table => table["ClusterConfiguration"] ?? string.Empty)], basePath)
            .Follow();
            return true;
        }
        finally
        {
            if (held is null)
            {
                foreach (IOperatorSurface surface in opened)
                {
                    (surface as IDisposable)?.Dispose();
                }
            }
        }
    }

    // The tables of Clusters, in the order they are named.
    private static IConfigurationSection[] Clusters(IConfiguration configuration)
    {
        return [.. configuration.GetSection(ClustersKey).GetChildren()];
    }

    /// <summary>
    /// The one surface a host reads where it reads one: the document's choice,
    /// the first of its <c>Clusters</c> where it names several. A command and a
    /// prompt answer one publication, because a rollup or a sum over two
    /// clusters would be a figure at a scope that is in neither tree (ADR-0052,
    /// amendment 2026-09-20).
    /// </summary>
    /// <exception cref="InvalidOperationException">What <see cref="Open"/>
    /// refuses.</exception>
    public static IOperatorSurface OpenFirst(IConfiguration configuration, string basePath)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        IConfigurationSection[] clusters = Clusters(configuration);

        return clusters.Length == 0
            ? Open(configuration, basePath)
            : Opened(static asked => Cluster(asked, 0), configuration, basePath, keeper: null);
    }

    // The cluster at `at` of Clusters, as the runtime is asked for it.
    private static void Cluster(Utf8JsonWriter asked, int at)
    {
        asked.WriteString("asked", "cluster");
        asked.WriteNumber("cluster", at);
    }

    // What the runtime decides a surface is (operate::surface::choice): its
    // word and where it reads, and what a remote presents and trusts.
    internal sealed record ChoiceAnswer(
        string? Surface,
        string? Path,
        string? Endpoint,
        string? Address,
        bool Kept,
        string? Certificate,
        string? Key,
        string? Anchors);
}
