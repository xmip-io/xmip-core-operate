using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 25 of the header: every Report listed, and one opened
// (RuntimeReports).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.ReportEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Report(
        string act, string arguments, Span<byte> json, nuint capacity, out nuint length);
}
