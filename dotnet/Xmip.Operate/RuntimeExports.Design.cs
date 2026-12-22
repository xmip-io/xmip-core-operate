using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 10 of the header: cluster.xmip read, edited and sliced
// (RuntimeDesign); and the one shape sections 10, 20, 27 and 28 share.
internal static partial class RuntimeExports
{
    /// <summary>The header's one shape for text asked of the runtime: text
    /// and an argument in, OK with the answer, INVALID or MALFORMED with the refusal
    /// written into <paramref name="answer"/>, and the true length in
    /// <paramref name="length"/> whether or not it fit
    /// (<see cref="RuntimeDesign.TryCall"/>).</summary>
    internal delegate XmipStatus TextAnswer(
        string input, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.IntegrationEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Integration(
        string cluster, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ClusterViewsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ClusterViews(
        string cluster, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ClusterTopologyEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ClusterTopology(
        string cluster, string file, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.FilterStructureEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus FilterStructure(
        string filter, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.FilterTextEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus FilterText(
        string structure, string argument, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ClusterEditEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ClusterEdit(
        string cluster, string edit, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ClusterSlicesEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ClusterSlices(
        string cluster, string node, Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ClusterSignedSliceEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ClusterSignedSlice(
        string cluster, string argument, Span<byte> answer, nuint capacity, out nuint length);
}
