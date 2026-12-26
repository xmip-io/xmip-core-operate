using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// What came of an action on one object (ADR-0052, amendment 2026-12-09):
/// the node that owns it decided, after checking it was still what its asker
/// found it as, and audited it there. The executable, the PowerShell module
/// and the GUIs emit this one shape, one per object.
/// </summary>
/// <param name="Node">The node that owns the object.</param>
/// <param name="Target">What it is called there.</param>
/// <param name="Type">Its type's name: Message, Journey, Subscription.</param>
/// <param name="Action">The action's name: Replay, Resume, Pause.</param>
/// <param name="Outcome">Taken, asked, refused or uncertain.</param>
/// <param name="Said">The node's sentence, or why it was not asked.</param>
public sealed record ObjectActed(
    string Node, string Target, string Type, string Action, Acted Outcome, string Said)
{
    /// <summary>Whether the node took it.</summary>
    public bool Applied => Outcome == Acted.Taken;
}
