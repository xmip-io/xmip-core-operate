using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 12 of the header: the technologies a runtime carries
// (RuntimeCatalogue).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.TechnologyCatalogueEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus TechnologyCatalogue(
        string technology, Span<byte> json, nuint capacity, out nuint length);
}
