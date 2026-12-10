using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Sections 19, 22 and 23 of the header: a person's certificate, a node's
// issued by the cluster's own authority, and that authority kept in a
// folder (RuntimeCertificates). A xmip_slice of bytes has the layout of a
// xmip_str (the header's typedef), so a key, what a request signs and a
// signature cross as bytes the caller holds, pinned, never copied.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.OperatorRequestEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperatorRequest(
        string person, string folder, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperatorInformationEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperatorInformation(
        string person,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> publicKey,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperatorAssembleEntrypoint)]
    internal static safe partial XmipStatus OperatorAssemble(
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> information,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> signature,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.OperatorKeepEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperatorKeep(
        string path, string text, byte replace, Span<byte> answer, nuint capacity,
        out nuint length);

    // A node's build only, as the three below.
    [LibraryImport(Library, EntryPoint = OperateAbi.OperatorSignEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperatorSign(
        string configuration, string request, Span<byte> answer, nuint capacity,
        out nuint length);

    // Section 10's text shape (TextAnswer).
    [LibraryImport(Library, EntryPoint = OperateAbi.OperatorSignFileEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus OperatorSignFile(
        string request, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.NodeIssueEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus NodeIssue(
        string authority,
        string name,
        string node,
        string names,
        string folder,
        Span<byte> answer,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.AuthorityEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Authority(
        string act, string arguments, Span<byte> answer, nuint capacity, out nuint length);

    // Section 10's text shape (TextAnswer).
    [LibraryImport(Library, EntryPoint = OperateAbi.AuthorityNameEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus AuthorityName(
        string cluster, string argument, Span<byte> answer, nuint capacity, out nuint length);
}
