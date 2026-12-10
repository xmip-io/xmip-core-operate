using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 27 of the header: a configuration document read, written and one
// key of it set (RuntimeDocuments), each in the shape RuntimeDesign.Call
// asks.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.DocumentReadEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DocumentRead(
        string text, string argument, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.DocumentWriteEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DocumentWrite(
        string json, string argument, Span<byte> text, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.DocumentSetEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DocumentSet(
        string text, string edit, Span<byte> answer, nuint capacity, out nuint length);
}
