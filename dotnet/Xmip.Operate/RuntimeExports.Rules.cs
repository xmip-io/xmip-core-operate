using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 7 of the header: the rules a surface calls instead of keeping its
// own (RuntimeRules). A word answered is the library's static text, there for
// as long as it is loaded; a part or a node of text given is a borrow of the
// bytes given, which the caller holds (HeldUtf8) until it has read it.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeContainsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeContains(
        string scope, string candidate, out byte contains);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeMatchesEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeMatches(
        string candidate, string pattern, out byte matches);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopePartsEntrypoint)]
    internal static safe partial XmipStatus ScopeParts(
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> scope,
        Span<XmipStr> parts,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeNodeEntrypoint)]
    internal static safe partial XmipStatus ScopeNode(
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> scope,
        out XmipStr node,
        out XmipStr stage);

    [LibraryImport(Library, EntryPoint = OperateAbi.StageWordsEntrypoint)]
    internal static safe partial XmipStatus StageWords(
        Span<XmipStr> words, nuint capacity, out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.RoleWordsEntrypoint)]
    internal static safe partial XmipStatus RoleWords(
        Span<XmipStr> words, nuint capacity, out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.RoleDeclaredEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus RoleDeclared(
        string declared,
        Span<XmipStr> roles,
        nuint rolesCapacity,
        out nuint count,
        Span<byte> said,
        nuint saidCapacity,
        out nuint saidLength);

    [LibraryImport(Library, EntryPoint = OperateAbi.RoleStagesEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus RoleStages(
        string role, Span<XmipStr> stages, nuint capacity, out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.RolePurposeEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus RolePurpose(
        string declared, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.HealthWordEntrypoint)]
    internal static safe partial XmipStatus HealthWord(HealthState health, out XmipStr word);

    [LibraryImport(Library, EntryPoint = OperateAbi.HealthColorEntrypoint)]
    internal static safe partial XmipStatus HealthColor(HealthState health, out XmipStr color);

    [LibraryImport(Library, EntryPoint = OperateAbi.HealthMeaningEntrypoint)]
    internal static safe partial XmipStatus HealthMeaning(HealthState health, out XmipStr meaning);

    [LibraryImport(Library, EntryPoint = OperateAbi.HealthNamedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus HealthNamed(string word, out HealthState health);

    [LibraryImport(Library, EntryPoint = OperateAbi.HealthOrderEntrypoint)]
    internal static safe partial XmipStatus HealthOrder(
        ReadOnlySpan<XmipHealthEntry> entries, nuint count, Span<nuint> order);

    [LibraryImport(Library, EntryPoint = OperateAbi.HealthRolledEntrypoint)]
    internal static safe partial XmipStatus HealthRolled(HealthState worst, out HealthState rolled);

    [LibraryImport(Library, EntryPoint = OperateAbi.CountedWordEntrypoint)]
    internal static safe partial XmipStatus CountedWord(Counted counted, out XmipStr word);

    [LibraryImport(Library, EntryPoint = OperateAbi.CountedMeaningEntrypoint)]
    internal static safe partial XmipStatus CountedMeaning(Counted counted, out XmipStr meaning);

    [LibraryImport(Library, EntryPoint = OperateAbi.StageCountedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus StageCounted(string stage, out Counted counted);

    [LibraryImport(Library, EntryPoint = OperateAbi.StagePausableEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus StagePausable(string stage, out byte pausable);

    [LibraryImport(Library, EntryPoint = OperateAbi.StageLocationEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus StageLocation(string stage, out XmipStr location);

    [LibraryImport(Library, EntryPoint = OperateAbi.StageTitleEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus StageTitle(string stage, out XmipStr title);

    [LibraryImport(Library, EntryPoint = OperateAbi.CapabilityPublishedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus CapabilityPublished(
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> scope,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> evidence,
        out XmipStr node,
        Span<XmipStr> roles,
        nuint rolesCapacity,
        out nuint rolesCount,
        Span<XmipStr> named,
        nuint namedCapacity,
        out nuint namedCount,
        Span<byte> said,
        nuint saidCapacity,
        out nuint saidLength);

    [LibraryImport(Library, EntryPoint = OperateAbi.CapabilityEntryEntrypoint)]
    internal static safe partial XmipStatus CapabilityEntry(
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> entry,
        out XmipStr node,
        Span<XmipStr> roles,
        nuint rolesCapacity,
        out nuint rolesCount,
        Span<byte> said,
        nuint saidCapacity,
        out nuint saidLength);
}
