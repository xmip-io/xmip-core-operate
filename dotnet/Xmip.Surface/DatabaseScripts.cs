using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The upgrade scripts the runtime wrote (<see cref="RuntimeDatabases"/>, section
/// 20), written once for every surface into the folder an operator names:
/// <c>xmip database --out</c> and <c>Get-XmipDatabaseScript -Path</c>
/// (ADR-0015, amendment 2026-10-20). Nothing is overwritten: where any script
/// is there already, none is written and the refusal names it.
/// </summary>
public static class DatabaseScripts
{
    /// <summary>
    /// Each of <paramref name="upgrade"/>'s scripts written into
    /// <paramref name="folder"/>, made where it is missing: true with the paths
    /// <paramref name="written"/>, in the order to run them; or false with
    /// <paramref name="refusal"/> naming the file already there.
    /// </summary>
    public static bool TryWrite(
        DatabaseUpgrade upgrade,
        string folder,
        [NotNullWhen(true)] out IReadOnlyList<string>? written,
        [NotNullWhen(false)] out string? refusal)
    {
        // The refusal and the writing are the runtime's
        // (xmip_database_write_v1), the ones xmip database --out writes by.
        if (!RuntimeLibrary.TryGetSection(
            static rules => rules.Databases,
            RuntimeDatabases.Entrypoints,
            out RuntimeDatabases? databases,
            out refusal))
        {
            written = null;
            return false;
        }

        return databases.TryWrite(upgrade, folder, out written, out refusal);
    }
}
