using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 15 of the header: the Dead Message Queues of the nodes running in
// this process (RuntimeDeadMessages), and a publication's.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.DeadMessagesEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DeadMessages(
        string node, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationDeadMessagesEntrypoint)]
    internal static safe partial XmipStatus PublicationDeadMessages(
        PublicationHandle publication, Span<byte> json, nuint capacity, out nuint length);
}
