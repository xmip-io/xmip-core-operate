using System.Diagnostics.CodeAnalysis;
using Xmip.Operate;

namespace Xmip.Surface;

public partial interface IOperatorSurface
{
    /// <summary>Read only this connected cluster's audit. A snapshot supplies none.</summary>
    public bool TryAudit(
        AuditQuery query, HeldCaller? caller,
        [NotNullWhen(true)] out AuditRead? read,
        [NotNullWhen(false)] out string? refusal)
    {
        read = null;
        refusal = $"No audit connection is available for this loaded cluster. {Source}";
        return false;
    }
}
