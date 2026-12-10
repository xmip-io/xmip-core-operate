using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 29 of the header: a Work Process's Instances (RuntimeInstances),
// and a publication's.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.InstancesEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Instances(
        string node,
        string workProcess,
        uint most,
        Span<byte> json,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationInstancesEntrypoint)]
    internal static safe partial XmipStatus PublicationInstances(
        PublicationHandle publication, Span<byte> json, nuint capacity, out nuint length);
}
