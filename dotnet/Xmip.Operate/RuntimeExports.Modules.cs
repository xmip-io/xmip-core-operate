using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 26 of the header: a module library probed (RuntimeModules).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.ModuleProbeEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ModuleProbe(
        string library, Span<byte> json, nuint capacity, out nuint length);
}
