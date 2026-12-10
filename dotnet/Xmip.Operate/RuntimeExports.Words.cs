using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 28.3 of the header: what a surface says and how it orders a list
// (RuntimeWords). A word answered is the library's static text.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.PhraseEntrypoint)]
    internal static safe partial XmipStatus Phrase(Phrase which, out XmipStr phrase);

    [LibraryImport(Library, EntryPoint = OperateAbi.ActOutcomeEntrypoint)]
    internal static safe partial XmipStatus ActOutcome(
        XmipStatus status, out Acted outcome, out XmipStr word);

    [LibraryImport(Library, EntryPoint = OperateAbi.StatusMeaningEntrypoint)]
    internal static safe partial XmipStatus StatusMeaning(
        XmipStatus code, out XmipStatusMeaning meaning);

    [LibraryImport(Library, EntryPoint = OperateAbi.BoundariesEntrypoint)]
    internal static safe partial XmipStatus Boundaries(out XmipBoundaries boundaries);

    [LibraryImport(Library, EntryPoint = OperateAbi.SentenceEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Sentence(
        Sentence which,
        string first,
        string second,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ActSaidEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ActSaid(
        Acted outcome, string result, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.AgeEntrypoint)]
    internal static safe partial XmipStatus Age(
        long observed, long now, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.FigureEntrypoint)]
    internal static safe partial XmipStatus Figure(
        byte has, ulong value, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.FiguresLineEntrypoint)]
    internal static safe partial XmipStatus FiguresLine(
        ReadOnlySpan<byte> has,
        ReadOnlySpan<ulong> values,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.PressureLineEntrypoint)]
    internal static safe partial XmipStatus PressureLine(
        ReadOnlySpan<byte> has,
        ReadOnlySpan<ulong> values,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.TextEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Text(
        TextForm which, string text, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.WhoEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Who(
        string stated, string user, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ValidatedEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus Validated(
        string path,
        XmipStatus status,
        [MarshalUsing(typeof(XmipStrListMarshaller))] ReadOnlySpan<string> problems,
        nuint problemsCount,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.RunSaidEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus RunSaid(
        string run, string argument, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.CapabilitySaidEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus CapabilitySaid(
        string declaration, string argument, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ClusterSaidEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ClusterSaid(
        string cluster, string argument, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ListQueryEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ListQuery(
        NounList list,
        string entries,
        string query,
        Span<byte> said,
        nuint capacity,
        out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.ListColumnsEntrypoint)]
    internal static safe partial XmipStatus ListColumns(
        NounList list, Span<XmipStr> columns, nuint capacity, out nuint count);

    [LibraryImport(Library, EntryPoint = OperateAbi.ListWordsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus ListWords(
        ListWord which,
        string first,
        string second,
        Span<byte> said,
        nuint capacity,
        out nuint length);
}
