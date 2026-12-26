using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>A secret set through the node a listener reaches, and the secrets
/// it keeps listed, never a value (ADR-0019, amendment 2026-10-29).</summary>
public abstract partial class ListenerOperator
{
    /// <inheritdoc />
    public bool TrySecrets(
        string node,
        HeldCaller? caller,
        [NotNullWhen(true)] out IReadOnlyList<SecretRecord>? secrets,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (!_held.Node.TrySecrets(caller, node, out string? said, out refusal))
        {
            secrets = null;
            return false;
        }

        secrets = SecretRecord.Listed(said);
        refusal = null;
        return true;
    }

    /// <inheritdoc />
    public SecretOperation SetSecret(
        string node,
        string name,
        string kind,
        ReadOnlySpan<byte> utf8,
        string who,
        HeldCaller? caller)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(name);

        // The bytes pass on as they came: no string is made of them, and the
        // caller wipes them.
        (bool applied, int outcome, string result) =
            _held.Node.SetSecret(caller, node, name, kind, utf8);
        return new SecretOperation(node, name, applied, result)
        {
            Outcome = HeldSurface.Outcome(outcome),
        };
    }
}
