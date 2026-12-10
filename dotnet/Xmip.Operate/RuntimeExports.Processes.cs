using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 13 of the header: a System Process declared (RuntimeProcesses).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.ProcessDeclareEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ProcessDeclare(
        string name,
        string location,
        string purpose,
        [MarshalUsing(typeof(XmipStrListMarshaller))] ReadOnlySpan<string> properties,
        nuint propertiesCount,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ProcessDeclarationsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ProcessDeclarations(
        string directory, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ProcessUndeclareEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ProcessUndeclare(
        string file, Span<byte> said, nuint capacity, out nuint length);
}
