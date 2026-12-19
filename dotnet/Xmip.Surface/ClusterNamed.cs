using System.Runtime.CompilerServices;
using System.Text.Json;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// A cluster as every surface shows it where it shows its name (ADR-0028,
/// amendments 2026-11-28): <see cref="Shown"/>, the short name its file
/// declares, else its name, and <see cref="Title"/>, the tooltip beside it,
/// carrying the file's name, the short name where it is not the cluster's
/// name, the cluster's name and the file (the owner, 2026-11-28: <i>Also all
/// UI need to use tooltips for explanation and underlying information</i>).
/// Both are the runtime's (<c>operate::surface::cluster_named</c>, asked
/// through <c>xmip_cluster_said_v1</c>), so the command line, the PowerShell
/// module and every GUI say one thing.
/// </summary>
/// <param name="Name">The cluster's name, as its file declares it and its
/// publisher says it.</param>
/// <param name="Naming">How its publisher names it for a person.</param>
public sealed record ClusterNamed(string Name, PublishedNaming Naming)
{
    /// <summary>The cluster <paramref name="name"/> as <paramref name="surface"/>'s
    /// publisher names it.</summary>
    public static ClusterNamed Of(string name, IOperatorSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);

        return new ClusterNamed(name, surface.Naming());
    }

    /// <summary>What a surface shows for the cluster: its short name, else
    /// its name.</summary>
    public string Shown => Said().Shown ?? string.Empty;

    /// <summary>The tooltip beside it; empty where nothing is said.</summary>
    public string Title => Said().Title ?? string.Empty;

    /// <summary>The selector's tooltip: configuration filename and source path.</summary>
    public string SelectionTitle => Said().SelectionTitle ?? string.Empty;

    // The runtime's answer, asked once per record: a view asks it each time
    // it is drawn.
    private static readonly ConditionalWeakTable<ClusterNamed, ClusterSaid> s_answers = [];

    private ClusterSaid Said()
    {
        return s_answers.GetValue(this, static held => held.Ask());
    }

    private ClusterSaid Ask()
    {
        string cluster = JsonText.Document(writer =>
        {
            writer.WriteString("name", Name);
            writer.WriteString("short_name", Naming.ShortName);
            writer.WriteString("file", Naming.File);
        });

        return JsonSerializer.Deserialize(
                RuntimeLibrary.Rules.Sentences.ClusterSaid(cluster),
                SurfaceJson.Default.ClusterSaid)
            ?? new ClusterSaid(null, null, null);
    }

    // What the runtime says of a cluster's name: what is shown, and the
    // tooltip beside it.
    internal sealed record ClusterSaid(string? Shown, string? Title, string? SelectionTitle);
}
