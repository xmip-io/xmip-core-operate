using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 8 of the header: a publication and a curve, read by the runtime
// (PublicationReader). What a handle answers is a borrow of it, good until it
// is freed; a word or a meaning is the library's static text.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationLinkTrafficEntrypoint)]
    internal static safe partial XmipStatus PublicationLinkTraffic(
        PublicationHandle publication,
        Span<XmipLinkTraffic> traffic,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationReadEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus PublicationRead(
        string text,
        out PublicationHandle publication,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    // Unsafe: the caller vouches the publication is the runtime's and freed
    // once (PublicationHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationFreeEntrypoint)]
    internal static unsafe partial void PublicationFree(nint publication);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationHeadEntrypoint)]
    internal static safe partial XmipStatus PublicationHead(
        PublicationHandle publication, out XmipPublicationHead head);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationRecordsEntrypoint)]
    internal static safe partial XmipStatus PublicationRecords(
        PublicationHandle publication,
        Span<XmipHealthEntry> records,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationCountsEntrypoint)]
    internal static safe partial XmipStatus PublicationCounts(
        PublicationHandle publication,
        Span<XmipMeasurement> counts,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationNodesEntrypoint)]
    internal static safe partial XmipStatus PublicationNodes(
        PublicationHandle publication,
        Span<XmipTopologyNode> nodes,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationLinksEntrypoint)]
    internal static safe partial XmipStatus PublicationLinks(
        PublicationHandle publication,
        Span<XmipTopologyLink> links,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationRunEntrypoint)]
    internal static safe partial XmipStatus PublicationRun(
        PublicationHandle publication,
        RunList list,
        Span<XmipStr> words,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationFromToEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus PublicationFromTo(
        PublicationHandle publication,
        string scope,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationLayoutEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus PublicationLayout(
        PublicationHandle publication,
        string focus,
        [MarshalUsing(typeof(XmipStrListMarshaller))] ReadOnlySpan<string> shown,
        nuint shownCount,
        Span<XmipTopologyPlace> places,
        nuint capacity,
        out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.TopologyKindWordsEntrypoint)]
    internal static safe partial XmipStatus TopologyKindWords(
        TopologyNodeKind kind, out XmipStr word, out XmipStr name);

    [LibraryImport(Library, EntryPoint = OperateAbi.TopologyOriginWordsEntrypoint)]
    internal static safe partial XmipStatus TopologyOriginWords(
        TopologyOrigin origin, out XmipStr word, out XmipStr name);

    [LibraryImport(Library, EntryPoint = OperateAbi.TopologyPatternWordsEntrypoint)]
    internal static safe partial XmipStatus TopologyPatternWords(
        CommunicationPattern pattern, out XmipStr word, out XmipStr name);

    [LibraryImport(Library, EntryPoint = OperateAbi.TopologyRelationWordsEntrypoint)]
    internal static safe partial XmipStatus TopologyRelationWords(
        TopologyRelation relation, out XmipStr word, out XmipStr name);

    [LibraryImport(Library, EntryPoint = OperateAbi.TopologyPatternMeaningEntrypoint)]
    internal static safe partial XmipStatus TopologyPatternMeaning(
        CommunicationPattern pattern, out XmipStr meaning);

    [LibraryImport(Library, EntryPoint = OperateAbi.TopologyRelationMeaningEntrypoint)]
    internal static safe partial XmipStatus TopologyRelationMeaning(
        TopologyRelation relation, out XmipStr meaning);

    [LibraryImport(Library, EntryPoint = OperateAbi.CurveReadEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus CurveRead(
        string text,
        out CurveHandle curve,
        Span<byte> report,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.CurvePointsEntrypoint)]
    internal static safe partial XmipStatus CurvePoints(
        CurveHandle curve, Span<XmipMeasurement> points, nuint capacity, out nuint count);

    // Unsafe: the caller vouches the curve is the runtime's and freed once
    // (CurveHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.CurveFreeEntrypoint)]
    internal static unsafe partial void CurveFree(nint curve);
}
