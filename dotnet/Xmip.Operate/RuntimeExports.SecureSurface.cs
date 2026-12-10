using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 21 of the header: a web host's secure surface, its listener and
// each browser's session (RuntimeSecureSurface, SecureSurfaceListener,
// SecureSurfaceSession). A node's build only.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.HostIssueEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus HostIssue(
        string authority,
        string name,
        string host,
        string folder,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    // The private key crosses as bytes the caller holds and overwrites
    // (PinnedSecret).
    [LibraryImport(Library, EntryPoint = OperateAbi.ListenerOpenEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ListenerOpen(
        Protection protection,
        string listen,
        string certificate,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> key,
        string anchors,
        out ListenerHandle listener,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ListenerAddressEntrypoint)]
    internal static safe partial XmipStatus ListenerAddress(
        ListenerHandle listener, Span<byte> address, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ListenerAcceptEntrypoint)]
    internal static safe partial XmipStatus ListenerAccept(
        ListenerHandle listener,
        out SessionHandle session,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ListenerStopEntrypoint)]
    internal static safe partial void ListenerStop(ListenerHandle listener);

    // Unsafe: the caller vouches the listener is the runtime's and freed once
    // (ListenerHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.ListenerFreeEntrypoint)]
    internal static unsafe partial void ListenerFree(nint listener);

    [LibraryImport(Library, EntryPoint = OperateAbi.SessionPeerEntrypoint)]
    internal static safe partial XmipStatus SessionPeer(
        SessionHandle session, Span<byte> certificate, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.CallerProvenEntrypoint)]
    internal static safe partial XmipStatus CallerProven(
        SessionHandle session, out ulong caller, Span<byte> name, nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SessionEndsEntrypoint)]
    internal static safe partial XmipStatus SessionEnds(
        SessionHandle session, Span<byte> ends, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SessionReadEntrypoint)]
    internal static safe partial XmipStatus SessionRead(
        SessionHandle session, Span<byte> read, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SessionWriteEntrypoint)]
    internal static safe partial XmipStatus SessionWrite(
        SessionHandle session, [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> bytes);

    [LibraryImport(Library, EntryPoint = OperateAbi.SessionCloseEntrypoint)]
    internal static safe partial void SessionClose(SessionHandle session);

    // Unsafe: the caller vouches the session is the runtime's and freed once
    // (SessionHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.SessionFreeEntrypoint)]
    internal static unsafe partial void SessionFree(nint session);
}
