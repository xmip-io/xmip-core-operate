using System.Text.Json;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// A cluster's <c>cluster.xmip</c> as the runtime views it, artifact kind by
/// artifact kind (<c>xmip_operate.h</c> section 10,
/// <c>xmip_cluster_views_v1</c>; ADR-0064, amendment 2026-10-03): what the
/// VS Code designer draws and the Operation Desktop's Configure page draws.
/// Every kind, title, entry, field and sentence is the runtime's answer read
/// as it came; nothing here decides what the file holds (ADR-0031,
/// amendment 2026-10-05).
/// </summary>
/// <param name="Cluster">The cluster's <c>[service] cluster_name</c>; empty
/// when it names none.</param>
/// <param name="IsCluster">Whether the text is a cluster's file, declaring
/// its nodes — the runtime's <c>document</c>; a node's own document is
/// never edited.</param>
/// <param name="Views">One per artifact kind, in the order the runtime
/// lists them.</param>
public sealed record ConfigurationViews(
    string Cluster, bool IsCluster, IReadOnlyList<ArtifactView> Views)
{
    /// <summary>The short name the file declares, <c>[service] short_name</c>,
    /// which a designer shows for the cluster; empty when it declares none
    /// (ADR-0028, amendment 2026-11-28).</summary>
    public string ShortName { get; init; } = string.Empty;

    /// <summary>The view of <paramref name="kind"/>, or null where the runtime
    /// answers none.</summary>
    public ArtifactView? Of(string kind)
    {
        return Views.FirstOrDefault(view => view.Kind == kind);
    }

    /// <summary>Read the runtime's views of <paramref name="text"/>. False,
    /// with the reader's sentence in <paramref name="refusal"/>, when the
    /// text is not TOML.</summary>
    public static bool TryRead(string text, out ConfigurationViews views, out string refusal)
    {
        if (RuntimeLibrary.TryGetDesign(out RuntimeDesign? design, out string? missing))
        {
            return TryRead(design, text, out views, out refusal);
        }

        views = new ConfigurationViews(string.Empty, false, []);
        refusal = missing;
        return false;
    }

    /// <summary>As <see cref="TryRead(string, out ConfigurationViews, out string)"/>,
    /// through <paramref name="design"/>.</summary>
    public static bool TryRead(
        RuntimeDesign design, string text, out ConfigurationViews views, out string refusal)
    {
        ArgumentNullException.ThrowIfNull(design);

        if (!design.TryViews(text, out string? answer, out string? refused))
        {
            views = new ConfigurationViews(string.Empty, false, []);
            refusal = refused;
            return false;
        }

        views = Parse(answer);
        refusal = string.Empty;
        return true;
    }

    /// <summary>The header's JSON, read.</summary>
    public static ConfigurationViews Parse(string json)
    {
        ViewsAnswer? root = JsonSerializer.Deserialize(json, SurfaceJson.Default.ViewsAnswer);

        return new ConfigurationViews(
            root?.Cluster ?? string.Empty,
            root?.Document == "cluster",
            [.. (root?.Views ?? []).Select(View)])
        {
            ShortName = root?.ShortName ?? string.Empty,
        };
    }

    private static ArtifactView View(ViewAnswer view)
    {
        return new ArtifactView(
            view.Kind ?? string.Empty,
            view.Title ?? string.Empty,
            view.Note,
            [.. (view.Entries ?? []).Select(Entry)],
            [.. (view.Places ?? []).Select(place =>
                new ArtifactPlace(SurfaceJson.Words(place.Section), place.Scope ?? string.Empty))]);
    }

    private static ArtifactEntry Entry(EntryAnswer entry)
    {
        return new ArtifactEntry(
            SurfaceJson.Words(entry.Section),
            entry.Name ?? string.Empty,
            entry.Scope ?? string.Empty,
            [.. (entry.Fields ?? []).Select(field =>
                new ArtifactField(
                    SurfaceJson.Words(field.Key),
                    field.Value ?? string.Empty,
                    field.Kind ?? string.Empty)
                {
                    Meaning = field.Meaning ?? string.Empty,
                })],
            SurfaceJson.Words(entry.Problems),
            [.. (entry.Offered ?? []).Select(Offer)])
        {
            Identities = entry.Identities ?? [],
        };
    }

    private static OfferedKey Offer(OfferedAnswer offered)
    {
        return new OfferedKey(
            offered.Key ?? string.Empty,
            offered.Kind ?? string.Empty,
            offered.Required,
            SurfaceJson.Words(offered.Choices),
            [.. (offered.Elements ?? []).Select(Offer)])
        {
            Meaning = offered.Meaning ?? string.Empty,
        };
    }

    // xmip_cluster_views_v1's answer as it crosses, read by Parse alone.
    internal sealed record ViewsAnswer(
        string? Cluster, string? Document, string? ShortName, ViewAnswer[]? Views);

    internal sealed record ViewAnswer(
        string? Kind, string? Title, string? Note, EntryAnswer[]? Entries, PlaceAnswer[]? Places);

    internal sealed record PlaceAnswer(string?[]? Section, string? Scope);

    internal sealed record EntryAnswer(
        string?[]? Section,
        string? Name,
        string? Scope,
        FieldAnswer[]? Fields,
        string?[]? Problems,
        OfferedAnswer[]? Offered,
        PartyIdentityRecord[]? Identities);

    internal sealed record FieldAnswer(
        string?[]? Key, string? Value, string? Kind, string? Meaning);

    internal sealed record OfferedAnswer(
        string? Key,
        string? Kind,
        bool Required,
        string?[]? Choices,
        OfferedAnswer[]? Elements,
        string? Meaning);
}
