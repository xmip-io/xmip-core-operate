namespace Xmip.Surface;

/// <summary>Selected cluster dependency evidence as returned by the shared report.</summary>
public sealed record ReportComparison(
    string Cluster,
    IReadOnlyList<IntegrationBranch> Integrations,
    IReadOnlyList<DependencyResource> Resources,
    IReadOnlyList<string> Nodes);
