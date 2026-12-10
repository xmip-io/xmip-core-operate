using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 6 of the header: the operator table, a node started from its file,
// and a configuration validated (Operator). Start and Validate are optional
// symbols, looked for before they are called.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.Entrypoint)]
    internal static safe partial XmipStatus Operate(uint version, out XmipOperate table);

    [LibraryImport(Library, EntryPoint = OperateAbi.StartEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Start(string path);

    [LibraryImport(Library, EntryPoint = OperateAbi.ValidateEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Validate(
        string configuration, Span<byte> report, nuint capacity, out nuint length);
}
