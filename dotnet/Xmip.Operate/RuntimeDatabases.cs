using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json.Nodes;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 20 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: the
/// scripts that upgrade each database on a server from one schema version to
/// a later one, adding only (open problem 41; ADR-0015, amendment
/// 2026-10-20). The schema, its versions and the scripts are
/// <c>xmip-core-persist</c>'s; this binds the one call for
/// <c>xmip database</c> and <c>Get-XmipDatabaseScript</c>, which write
/// none of their own.
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread. A node's build only, as sections 10 to 16.</remarks>
public sealed class RuntimeDatabases
{
    // What a schema's scripts are in practice, so one call answers; a longer
    // answer is asked for again at its true length.
    private const int Scripted = 16 * 1024;

    internal RuntimeDatabases()
    {
    }

    /// <summary>Section 20's symbols, which a node's runtime exports.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
        [OperateAbi.DatabaseUpgradeEntrypoint, OperateAbi.DatabaseWriteEntrypoint];

    /// <summary>
    /// The scripts of <paramref name="upgrade"/> written into
    /// <paramref name="folder"/>, made where it is not, none over a file —
    /// the paths written, in <paramref name="written"/>; or false with the
    /// runtime's sentence in <paramref name="refusal"/>
    /// (<c>xmip_database_write_v1</c>, the rule <c>xmip database --out</c>
    /// writes by).
    /// </summary>
    public bool TryWrite(
        DatabaseUpgrade upgrade,
        string folder,
        [NotNullWhen(true)] out IReadOnlyList<string>? written,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(upgrade);
        ArgumentNullException.ThrowIfNull(folder);

        string scripts = new JsonObject
        {
            ["version"] = upgrade.Version,
            ["scripts"] = new JsonArray(
            [
                .. upgrade.Scripts.Select(script => (JsonNode?)new JsonObject
                {
                    ["name"] = script.Name,
                    ["text"] = script.Text,
                }),
            ]),
        }.ToJsonString();

        written = null;

        if (!RuntimeDesign.TryCall(
            RuntimeExports.DatabaseWrite, scripts, folder, out string? answer, out refusal))
        {
            return false;
        }

        written =
        [
            .. OperateJson.Read(answer, OperateJson.Default.StringArray)
                .Select(OperateJson.Text),
        ];
        return true;
    }

    /// <summary>
    /// The scripts that bring each database on <paramref name="server"/> —
    /// <c>postgresql</c>, <c>mssql</c> or <c>mariadb</c> — from schema version
    /// <paramref name="from"/> to <paramref name="to"/>, zero for this build's,
    /// in <paramref name="upgrade"/>; or false with the runtime's sentence in
    /// <paramref name="refusal"/>.
    /// </summary>
    [SuppressMessage("Style", "IDE0072:Add missing cases",
        Justification = "XmipStatus is extensible: a module may add values.")]
    public bool TryUpgrade(
        string server,
        uint from,
        uint to,
        [NotNullWhen(true)] out DatabaseUpgrade? upgrade,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(server);

        (DatabaseUpgrade? answered, string? refused) = NativeAnswer.Ask<
            (string Server, uint From, uint To), (DatabaseUpgrade?, string?)>(
            (server, from, to),
            Scripted,
            static (state, into, out length) => RuntimeExports.DatabaseUpgrade(
                state.Server, state.From, state.To, into, (nuint)into.Length, out length),
            static (state, status, json) => status switch
            {
                XmipStatus.Ok => (Answered(
                    state.Server,
                    OperateJson.Read(json, OperateJson.Default.DatabaseUpgradeWire)), null),
                XmipStatus.Invalid => (null, Encoding.UTF8.GetString(json)),
                _ => (null, $"the runtime answered with {status}"),
            });

        if (answered is not null)
        {
            upgrade = answered;
            refusal = null;
            return true;
        }

        upgrade = null;
        refusal = refused ?? string.Empty;
        return false;
    }

    private static DatabaseUpgrade Answered(string server, DatabaseUpgradeWire answer)
    {
        return new DatabaseUpgrade(
            server,
            answer.Version,
            [
                .. answer.Scripts.Select(script => new DatabaseScript(
                    OperateJson.Text(script.Name), OperateJson.Text(script.Text))),
            ]);
    }
}
