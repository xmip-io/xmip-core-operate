using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

public abstract partial class ListenerOperator
{
    /// <inheritdoc />
    public bool TryAudit(
        AuditQuery query, HeldCaller? caller,
        [NotNullWhen(true)] out AuditRead? read,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _held.Node.TryAudit(query.Pairs(), caller, out read, out refusal);
    }
}
