using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 32 of the header: the lines of a map, drawn (RuntimeDrawing).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.DrawnLinesEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DrawnLines(
        string drawing, string argument, Span<byte> lines, nuint capacity, out nuint length);
}
