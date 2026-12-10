using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 17 of the header: a node reached at its operate listener, and this
// process's node served on one (RuntimeRemotes, RemoteNode, ServedNode); and
// section 24, a secret set through a node reached. A private key and a
// secret cross as bytes the caller holds and overwrites (PinnedSecret).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteOpenEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus RemoteOpen(
        string address,
        string certificate,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> key,
        string anchors,
        out RemoteHandle remote,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    // Unsafe: the runtime keeps the context and asks sign with it from any
    // thread until the remote is freed; the caller vouches the context stays
    // good until then (RemoteHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteOpenKeptEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static unsafe partial XmipStatus RemoteOpenKept(
        string address,
        string certificate,
        string anchors,
        delegate* unmanaged[Cdecl]<void*, XmipStr, byte*, nuint, nuint*, XmipStatus> sign,
        void* context,
        out RemoteHandle remote,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteOpenLocalEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus RemoteOpenLocal(
        string endpoint,
        uint withinMilliseconds,
        out RemoteHandle remote,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.RemotePublicationEntrypoint)]
    internal static safe partial XmipStatus RemotePublication(
        RemoteHandle remote, Span<byte> text, nuint capacity, out nuint length, out ulong revision);

    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteClusterEntrypoint)]
    internal static safe partial XmipStatus RemoteCluster(
        RemoteHandle remote, Span<byte> text, nuint capacity, out nuint length, out ulong revision);

    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteWaitEntrypoint)]
    internal static safe partial XmipStatus RemoteWait(
        RemoteHandle remote,
        uint follows,
        ulong seen,
        uint timeoutMilliseconds,
        out ulong told,
        out ulong revision,
        out byte reachable,
        out uint followed,
        Span<byte> reason,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteActEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus RemoteAct(
        RemoteHandle remote,
        ulong caller,
        string node,
        uint action,
        string objects,
        Span<byte> json,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteEndEntrypoint)]
    internal static safe partial void RemoteEnd(RemoteHandle remote);

    // Unsafe: the caller vouches the remote is the runtime's and freed once
    // (RemoteHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.RemoteFreeEntrypoint)]
    internal static unsafe partial void RemoteFree(nint remote);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperateServeEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperateServe(
        string listen,
        string certificate,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> key,
        string anchors,
        string observers,
        string operators,
        string developers,
        string program,
        out ServedHandle served,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperateServeLocalEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperateServeLocal(
        string local,
        string observers,
        string operators,
        string developers,
        string program,
        out ServedHandle served,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperateServedAddressEntrypoint)]
    internal static safe partial XmipStatus OperateServedAddress(
        ServedHandle served, Span<byte> address, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperatePostEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperatePost(ServedHandle served, string publication);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperatePostClusterEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperatePostCluster(
        ServedHandle served, string publication);

    // Unsafe: the caller vouches the listener is the runtime's and stopped
    // once (ServedHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.OperateServeStopEntrypoint)]
    internal static unsafe partial void OperateServeStop(nint served);

    // The value crosses as bytes the caller holds and overwrites once the
    // call returns: a secret is never left in memory of the marshaller's.
    [LibraryImport(Library, EntryPoint = OperateAbi.SecretEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Secret(
        RemoteHandle remote,
        ulong caller,
        string node,
        string name,
        string kind,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> value,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SecretsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Secrets(
        RemoteHandle remote,
        ulong caller,
        string node,
        Span<byte> json,
        nuint capacity,
        out nuint length);
}
