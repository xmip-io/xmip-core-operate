using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// What came of a <see cref="ScopeAction"/>: whether the node it is on took
/// it, and what it said. The executable and the PowerShell module emit this
/// one shape, so an exit code and a pipeline object agree.
/// </summary>
public sealed record ScopeOperation(
    string Scope, ScopeAction Action, bool Applied, string Result)
{
    /// <summary>What came of it: taken where it was applied, refused where
    /// it was not, unless the node's door said asked (<see cref="Acted"/>;
    /// ADR-0014, amendment 2026-12-09) or was lost before it answered.</summary>
    public Acted Outcome { get; init; } = Applied ? Acted.Taken : Acted.Refused;

    /// <summary>
    /// Who the runtime records as having acted — the evidence of the Paused
    /// mood: the name an operator stated (<c>xmip pause --who</c>,
    /// <c>Suspend-XmipScope -Who</c>), else the user this process runs as.
    /// One rule for every surface; until 2026-09-27 the GUI said
    /// <c>operator</c> for everyone and only the cmdlet could be told a name.
    /// </summary>
    public static string Who(string? stated)
    {
        return RuntimeLibrary.Rules.Sentences.Who(stated, Environment.UserName);
    }
}
