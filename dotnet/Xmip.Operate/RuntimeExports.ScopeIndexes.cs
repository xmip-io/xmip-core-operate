using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 28.1 of the header: a publication's scope tree, built once and
// asked by scope (RuntimeScopeIndexes). What an index answers borrows from
// the index, good while it is held.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexBuildEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexBuild(
        [MarshalUsing(typeof(HealthEntriesMarshaller))] IReadOnlyList<HealthRecord> records,
        nuint recordsLength,
        [MarshalUsing(typeof(CountsMarshaller))]
        IReadOnlyList<(string Scope, Counted Counted, ulong Value, DateTimeOffset? Observed)>
            counts,
        nuint countsLength,
        ulong revision,
        string source,
        out ScopeIndexHandle index);

    // Unsafe: the caller vouches the index is the runtime's and freed once
    // (ScopeIndexHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexFreeEntrypoint)]
    internal static unsafe partial void ScopeIndexFree(nint index);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexFactsEntrypoint)]
    internal static safe partial XmipStatus ScopeIndexFacts(
        ScopeIndexHandle index, out XmipScopeIndexFacts facts);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexPlacedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexPlaced(
        ScopeIndexHandle index, string scope, out XmipScopePlaced placed);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexChildrenEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexChildren(
        ScopeIndexHandle index,
        string scope,
        Span<XmipScopePlaced> children,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexListEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexList(
        ScopeIndexHandle index,
        uint which,
        string argument,
        Span<XmipStr> listed,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexLabelEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexLabel(
        ScopeIndexHandle index,
        [MarshalUsing(typeof(XmipStrMarshaller))] ReadOnlySpan<byte> scope,
        out XmipStr label);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexWorstAtStageEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexWorstAtStage(
        ScopeIndexHandle index, string stage, out long place);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexMeasureEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexMeasure(
        ScopeIndexHandle index,
        string scope,
        int counted,
        long nowUnixNanos,
        out XmipMeasurement measured);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexCapabilitiesEntrypoint)]
    internal static safe partial XmipStatus ScopeIndexCapabilities(
        ScopeIndexHandle index, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeIndexSelectEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeIndexSelect(
        ScopeIndexHandle index,
        string pattern,
        string source,
        Span<byte> json,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ScopeRelativeEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ScopeRelative(
        string scope, uint which, Span<byte> relative, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.FiguresSumEntrypoint)]
    internal static safe partial XmipStatus FiguresSum(
        ReadOnlySpan<XmipFigures> parts, nuint length, out XmipFigures sum);
}
