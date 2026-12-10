using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 30 of the header: what the type of an object does, and the preview
// before an operator confirms an action (RuntimeActions).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.ActionTypesEntrypoint)]
    internal static safe partial XmipStatus ActionTypes(
        Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ActionPreviewEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ActionPreview(
        string input, Span<byte> json, nuint capacity, out nuint length);
}
