using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 9 of the header: a program's audit record, recorded and read back
// (RuntimeAudit).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.AuditEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Audit(
        string program,
        string directory,
        string action,
        AuditPhase phase,
        AuditSeverity severity,
        string message,
        [MarshalUsing(typeof(XmipStrListMarshaller))] ReadOnlySpan<string> properties,
        nuint propertiesCount,
        out AuditKept kept,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.AuditReadEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus AuditRead(
        string directory,
        [MarshalUsing(typeof(XmipStrListMarshaller))] ReadOnlySpan<string> query,
        nuint queryCount,
        Span<byte> answer,
        nuint capacity,
        out nuint length);
}
