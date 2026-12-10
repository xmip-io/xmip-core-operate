namespace Xmip.Surface;

/// <summary>What a Report is opened for: the <paramref name="Report"/>
/// named, and the <paramref name="Configuration"/> it reads or its Quest
/// probes, by path — a node's configuration, or a cluster's
/// <c>cluster.xmip</c> with the <see cref="Node"/> it is sliced for, told
/// apart by the runtime by what the file holds.</summary>
public sealed record ReportProbe(string Report, string Configuration)
{
    /// <summary>The choice of the Report's parameter: <c>GDPR</c>.</summary>
    public string? Parameter { get; init; }

    /// <summary>The row of its second level to open in full: a
    /// requirement, a Party.</summary>
    public string? Row { get; init; }

    /// <summary>The node a cluster's <c>cluster.xmip</c> is sliced
    /// for.</summary>
    public string? Node { get; init; }

    /// <summary>The publication a surface holds, as its TOML text — a
    /// node's own or its cluster's gathered one: what the Firewall &amp; Proxy
    /// Report counts each crossing's attempts from, every other Report
    /// ignoring it; without one, nothing is counted.</summary>
    public string? Publication { get; init; }
}
