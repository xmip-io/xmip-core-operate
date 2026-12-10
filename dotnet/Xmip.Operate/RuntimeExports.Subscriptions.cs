using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 14 of the header: the Subscriptions of the nodes running in this
// process (RuntimeSubscriptions), and a publication's.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.SubscriptionsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Subscriptions(
        string node, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationSubscriptionsEntrypoint)]
    internal static safe partial XmipStatus PublicationSubscriptions(
        PublicationHandle publication, Span<byte> json, nuint capacity, out nuint length);
}
