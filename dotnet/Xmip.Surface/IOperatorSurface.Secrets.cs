using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

// The secrets a node keeps, listed and set through a surface (ADR-0019,
// amendment 2026-10-29).
public partial interface IOperatorSurface
{
    /// <summary>
    /// The secrets the node at <paramref name="node"/> keeps — empty, the
    /// one node this surface reaches — by name, kind and when set, never a
    /// value (ADR-0019, amendment 2026-10-29); false, with the node's words in
    /// <paramref name="refusal"/> and none listed, where it refused or did
    /// not answer — an answer, never a throw. The default reaches no node.
    /// </summary>
    public bool TrySecrets(
        string node,
        HeldCaller? caller,
        [NotNullWhen(true)] out IReadOnlyList<SecretRecord>? secrets,
        [NotNullWhen(false)] out string? refusal)
    {
        secrets = null;
        refusal = "this surface reaches no node, so lists no secrets";
        return false;
    }

    /// <summary>
    /// Set the secret <paramref name="name"/> of <paramref name="kind"/> to
    /// the UTF-8 <paramref name="utf8"/>, which the caller holds and wipes
    /// (<see cref="PinnedSecret"/>), through the node at
    /// <paramref name="node"/> — empty, the one node this surface reaches —
    /// by <paramref name="who"/>. The node keeps it in the Administration
    /// Database and a Location naming it presents it as it next connects.
    /// Who may act is decided by role, as for every act. The default
    /// declines: this surface reaches no node.
    /// </summary>
    public SecretOperation SetSecret(
        string node,
        string name,
        string kind,
        ReadOnlySpan<byte> utf8,
        string who,
        HeldCaller? caller)
    {
        return SecretOperation.Declined(node, name, "this surface reaches no node to set a secret");
    }
}
