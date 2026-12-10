using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 20 of the header: a database's schema upgraded between two
// releases, and its scripts written (RuntimeDatabases).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.DatabaseUpgradeEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DatabaseUpgrade(
        string server, uint from, uint to, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.DatabaseWriteEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DatabaseWrite(
        string scripts, string folder, Span<byte> json, nuint capacity, out nuint length);
}
