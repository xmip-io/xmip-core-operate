using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Sections 19 and 23 as a surface asks them of files and names: a person's
// request signed into its chain's file, and the name a cluster's own
// authority is made under, each the rule the command line calls
// (xmip_operator_sign_file_v1, xmip_authority_name_v1; ADR-0052, amendment
// 2026-11-17). A node's build only.
public sealed partial class RuntimeCertificates
{
    /// <summary>The symbols only a node's build exports, beside
    /// <see cref="NodeEntrypoints"/>.</summary>
    public static IReadOnlyList<string> WrittenEntrypoints { get; } =
        [OperateAbi.OperatorSignFileEntrypoint, OperateAbi.AuthorityNameEntrypoint];

    /// <summary>
    /// The request at <paramref name="request"/> signed by the authority the
    /// node configuration at <paramref name="configuration"/> names, its
    /// chain kept whole at <paramref name="keptAt"/> where one is named and
    /// never over a file: the chain, PEM, leaf first; or false with the
    /// runtime's sentence in <paramref name="refusal"/>, a remote build's
    /// words included.
    /// </summary>
    public bool TrySignFile(
        string request,
        string configuration,
        string? keptAt,
        [NotNullWhen(true)] out string? chain,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(configuration);

        chain = null;

        if (Lacks(_signsFiles, WrittenEntrypoints, out refusal))
        {
            return false;
        }

        string argument = new JsonObject
        {
            ["configuration"] = configuration,
            ["chain"] = keptAt,
        }.ToJsonString();

        return RuntimeDesign.TryCall(
            RuntimeExports.OperatorSignFile, request, argument, out chain, out refusal);
    }

    /// <summary>The name the cluster <paramref name="cluster"/> makes its own
    /// authority under, in <paramref name="name"/>; or false with why in
    /// <paramref name="refusal"/>, a remote build's words included.</summary>
    public bool TryAuthorityName(
        string cluster,
        [NotNullWhen(true)] out string? name,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(cluster);

        name = null;

        return !Lacks(_names, WrittenEntrypoints, out refusal)
            && RuntimeDesign.TryCall(
                RuntimeExports.AuthorityName, cluster, string.Empty, out name, out refusal);
    }
}
