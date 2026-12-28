using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 28.2 of the header: a surface opened, read, followed and asked to
// act (RuntimeSurfaces, SurfaceNode); and the words a surface's rules answer
// in section 10's text shape (TextAnswer).
internal static partial class RuntimeExports
{
    /// <summary>The header's one shape for what a surface is asked
    /// (<c>XmipSurfaceAskFn</c>): as the held caller <paramref name="caller"/>,
    /// 0 for this side, the answer or the refusal written into
    /// <paramref name="answer"/> and the true length in
    /// <paramref name="length"/> whether or not it fit.</summary>
    internal delegate XmipStatus SurfaceAsk(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceSnapshotEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceSnapshot(
        string path, uint within, out SurfaceHandle surface);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceLocalEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceLocal(
        string endpoint, uint within, out SurfaceHandle surface);

    // The key is a path: the runtime opens the file, the key never enters
    // this process.
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceRemoteEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceRemote(
        string address, string certificate, string key, string anchors,
        out SurfaceHandle surface);

    // Unsafe: the runtime keeps the context and asks sign with it from any
    // thread until the surface is freed; the caller vouches the context
    // stays good until then (KeptHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceRemoteKeptEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static unsafe partial XmipStatus SurfaceRemoteKept(
        string address,
        string certificate,
        string anchors,
        string keeper,
        delegate* unmanaged[Cdecl]<void*, XmipStr, byte*, nuint, nuint*, XmipStatus> sign,
        void* context,
        out SurfaceHandle surface);

    // Unsafe: the caller vouches the surface is the runtime's and freed once
    // (SurfaceHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceFreeEntrypoint)]
    internal static unsafe partial void SurfaceFree(nint surface);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceAnswersEntrypoint)]
    internal static safe partial XmipStatus SurfaceAnswers(SurfaceHandle surface, out byte answers);

    // The publication and its tree are handed over raw: the reading carries
    // them to their owner (SurfaceReading).
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceReadEntrypoint)]
    internal static safe partial XmipStatus SurfaceRead(
        SurfaceHandle surface,
        ulong seen,
        out nint publication,
        out nint index,
        Span<byte> head,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceWaitEntrypoint)]
    internal static safe partial XmipStatus SurfaceWait(
        SurfaceHandle surface, ulong seen, uint within, out ulong told, out ulong revision);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceWakeEntrypoint)]
    internal static safe partial XmipStatus SurfaceWake(SurfaceHandle surface);

    // The shape of SurfaceAsk, each.
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceSourceEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceSource(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceStandingEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceStanding(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfacePublishedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfacePublished(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceActEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceAct(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceControlEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceControl(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceFailedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceFailed(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceSecretsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceSecrets(
        SurfaceHandle surface,
        ulong caller,
        string input,
        string argument,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    // The argument is the secret's value: bytes the caller holds and
    // overwrites (PinnedSecret).
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceSetSecretEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceSetSecret(
        SurfaceHandle surface,
        ulong caller,
        string input,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> value,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    // Section 10's text shape (TextAnswer), each.
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceDecidedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceDecided(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceNamedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceNamed(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceUnlistedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceUnlisted(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfacePortAtEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfacePortAt(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceRemoteRefusalEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceRemoteRefusal(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceLocalRefusalEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceLocalRefusal(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceNotActedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceNotActed(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceUnnamedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceUnnamed(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);
}
