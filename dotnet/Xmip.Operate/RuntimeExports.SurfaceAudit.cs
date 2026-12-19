using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceAuditEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceAudit(
        SurfaceHandle surface, ulong caller, string input, string argument,
        Span<byte> answer, nuint capacity, out nuint length);
}
