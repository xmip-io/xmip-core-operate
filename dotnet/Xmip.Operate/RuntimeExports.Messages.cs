using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 16 of the header: the Messages that failed, by Send Port
// (RuntimeMessages), and a publication's.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.FailedMessagesEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus FailedMessages(
        string node,
        string port,
        ulong from,
        uint most,
        Span<byte> json,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationFailedMessagesEntrypoint)]
    internal static safe partial XmipStatus PublicationFailedMessages(
        PublicationHandle publication, Span<byte> json, nuint capacity, out nuint length);
}
