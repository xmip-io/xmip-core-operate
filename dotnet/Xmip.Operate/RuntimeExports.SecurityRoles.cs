using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 18 of the header: the role a caller holds, the one check every
// act passes, and a caller held and released (RuntimeSecurityRoles).
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.DirectoryRoleEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus DirectoryRole(
        ulong caller, string cluster, out int role);

    [LibraryImport(Library, EntryPoint = OperateAbi.SecurityRoleNamedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SecurityRoleNamed(string word, out int role);

    [LibraryImport(Library, EntryPoint = OperateAbi.SecurityRoleWordsEntrypoint)]
    internal static safe partial XmipStatus SecurityRoleWords(
        int role, out XmipStr word, out XmipStr description);

    [LibraryImport(Library, EntryPoint = OperateAbi.ActAdmittedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ActAdmitted(
        ulong caller,
        int role,
        string act,
        string target,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.CallerHoldEntrypoint)]
    internal static safe partial XmipStatus CallerHold(ulong caller, out ulong held);

    [LibraryImport(Library, EntryPoint = OperateAbi.CallerReleaseEntrypoint)]
    internal static safe partial void CallerRelease(ulong caller);

    [LibraryImport(Library, EntryPoint = OperateAbi.CallerNamedEntrypoint)]
    internal static safe partial XmipStatus CallerNamed(
        ulong caller, Span<byte> name, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.CallerProcessEntrypoint)]
    internal static safe partial XmipStatus CallerProcess(
        out ulong caller, Span<byte> said, nuint capacity, out nuint length);
}
