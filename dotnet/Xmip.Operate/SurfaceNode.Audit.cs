using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Xmip.Abi.Module;

namespace Xmip.Operate;

public sealed partial class SurfaceNode
{
    /// <summary>Read the selected connection's cluster audit, or its refusal.</summary>
    public bool TryAudit(
        IReadOnlyList<KeyValuePair<string, string>> query, HeldCaller? caller,
        [NotNullWhen(true)] out AuditRead? read,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(query);
        ObjectDisposedException.ThrowIf(!Enter(), this);
        try
        {
            string[][] pairs = [.. query.Select(pair => (string[])[pair.Key, pair.Value])];
            string input = JsonSerializer.Serialize(pairs, OperateJson.Default.StringArrayArray);
            (XmipStatus status, string said) = Text(
                RuntimeExports.SurfaceAudit, caller?.Handle ?? 0, input);
            if (status != XmipStatus.Ok)
            {
                read = null;
                refusal = said;
                return false;
            }
            read = RuntimeAudit.Answer(said);
            refusal = null;
            return true;
        }
        finally
        {
            Exit();
        }
    }
}
