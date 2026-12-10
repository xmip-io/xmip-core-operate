using System.Text.Json.Serialization;

namespace Xmip.Surface;

/// <summary>
/// The runtime's JSON answers as the surfaces read them, each shape's reader
/// generated when this assembly is built: no reflection, so the command
/// line's ahead-of-time publish keeps every one, and a member the runtime
/// names is matched by the header's own snake_case. A shape is declared
/// beside the one reader of it; what a surface writes goes through
/// <see cref="JsonText"/>.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(AuthorityCertificate.ExportAnswer))]
[JsonSerializable(typeof(AuthorityCertificate.ImportAnswer))]
[JsonSerializable(typeof(AuthorityCertificate.RecordAnswer))]
[JsonSerializable(typeof(AuthorityCertificate.RequestAnswer))]
[JsonSerializable(typeof(AuthorityCertificate.SignAnswer))]
[JsonSerializable(typeof(AuthorityCertificate.StateAnswer))]
[JsonSerializable(typeof(ClusterNamed.ClusterSaid))]
[JsonSerializable(typeof(ConfigurationViews.ViewsAnswer))]
[JsonSerializable(typeof(FailedMessageReader.PortAnswer))]
[JsonSerializable(typeof(NodeCapability.CapabilitySaid))]
[JsonSerializable(typeof(NodeSlice.SlicesAnswer))]
[JsonSerializable(typeof(ReportCatalog.ListingAnswer))]
[JsonSerializable(typeof(ReportCatalog.OpenAnswer))]
[JsonSerializable(typeof(RunHeader.RunSaid))]
[JsonSerializable(typeof(ScopeIndex.DeclaredAnswer[]))]
[JsonSerializable(typeof(ScopeIndex.SelectionAnswer))]
[JsonSerializable(typeof(SecretRecord.SecretsAnswer))]
[JsonSerializable(typeof(SliceDelivery.SignedAnswer))]
[JsonSerializable(typeof(SurfaceChoice.ChoiceAnswer))]
internal sealed partial class SurfaceJson : JsonSerializerContext
{
    /// <summary>A list of words as an answer carries it: an absent list is
    /// empty, and an absent word is empty.</summary>
    internal static string[] Words(string?[]? words)
    {
        return [.. (words ?? []).Select(word => word ?? string.Empty)];
    }
}
