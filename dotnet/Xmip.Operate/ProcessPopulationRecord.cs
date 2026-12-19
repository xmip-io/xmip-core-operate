using System.Text.Json;

namespace Xmip.Operate;

/// <summary>Native lifecycle facts read through an observing node, independently
/// of Instance lists.</summary>
public sealed record ProcessPopulationRecord(
    string Node, string Cluster, string WorkProcess, JsonElement? Lifecycle);
