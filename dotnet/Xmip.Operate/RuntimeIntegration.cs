using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>Offline Integration operations from section 10 of xmip_operate.h.</summary>
public sealed class RuntimeIntegration
{
    internal RuntimeIntegration()
    {
    }

    /// <summary>Independent of older designer operations.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } = [OperateAbi.IntegrationEntrypoint];

    /// <summary>Return the proposed document or the dependency refusal.</summary>
    public bool TryTransfer(
        string cluster,
        JsonObject request,
        [NotNullWhen(true)] out string? document,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(request);
        return RuntimeDesign.TryCall(
            RuntimeExports.Integration, cluster, request.ToJsonString(), out document, out refusal);
    }
}
