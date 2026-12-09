using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 8 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: a
/// publication — the file a node or a roll publishes its snapshot to — read by
/// the runtime's one reader, <c>observe::Publication</c>, and a curve — the
/// history file beside it — by <c>observe::Curve</c> (<see cref="Curve"/>). A surface that reads
/// a file hands the text here and gets a <see cref="Publication"/> back; the
/// file's keys, its words and what an unknown word falls back to are written
/// once, in Rust, and nowhere in .NET (ADR-0052 and ADR-0027, amendments
/// 2026-09-24; open problem 25).
/// </summary>
/// <remarks>
/// Each read holds a handle only for as long as it takes to copy what it
/// read out, then frees it; nothing borrowed outlives the call. One instance
/// serves a whole process from any thread.
/// </remarks>
public sealed partial class PublicationReader
{
    // A reader's report, a parser's sentence; a longer one is asked again.
    private const int Report = 1024;

    private readonly delegate* unmanaged[Cdecl]<XmipStr, nint*, byte*, nuint, nuint*, int> _read;
    private readonly delegate* unmanaged[Cdecl]<nint, void> _free;
    private readonly delegate* unmanaged[Cdecl]<nint, XmipPublicationHead*, int> _head;
    private readonly delegate* unmanaged[Cdecl]<nint, XmipHealthEntry*, nuint, nuint*, int>
        _records;
    private readonly delegate* unmanaged[Cdecl]<nint, XmipMeasurement*, nuint, nuint*, int> _counts;
    private readonly delegate* unmanaged[Cdecl]<nint, XmipTopologyNode*, nuint, nuint*, int> _nodes;
    private readonly delegate* unmanaged[Cdecl]<nint, XmipTopologyLink*, nuint, nuint*, int> _links;
    private readonly delegate* unmanaged[Cdecl]<nint, uint, XmipStr*, nuint, nuint*, int> _run;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, nint*, byte*, nuint, nuint*, int> _curve;
    private readonly delegate* unmanaged[Cdecl]<nint, XmipMeasurement*, nuint, nuint*, int> _points;
    private readonly delegate* unmanaged[Cdecl]<nint, void> _curveFree;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int> _kindWords;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int> _originWords;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int> _patternWords;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int> _relationWords;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, int> _patternMeaning;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, int> _relationMeaning;
    private readonly delegate* unmanaged[Cdecl]<
        nint, XmipStr, XmipStr*, nuint, XmipTopologyPlace*, nuint, nuint*, int> _layout;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int> _subscriptions;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int>
        _eventSubscriptions;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int> _deadMessages;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int> _failedMessages;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int> _instances;
    private readonly delegate* unmanaged[Cdecl]<nint, XmipStr, byte*, nuint, nuint*, int>
        _fromTo;

    internal PublicationReader(nint library)
    {
        _read = (delegate* unmanaged[Cdecl]<XmipStr, nint*, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationReadEntrypoint);
        _free = (delegate* unmanaged[Cdecl]<nint, void>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationFreeEntrypoint);
        _head = (delegate* unmanaged[Cdecl]<nint, XmipPublicationHead*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationHeadEntrypoint);
        _records = (delegate* unmanaged[Cdecl]<nint, XmipHealthEntry*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationRecordsEntrypoint);
        _counts = (delegate* unmanaged[Cdecl]<nint, XmipMeasurement*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationCountsEntrypoint);
        _nodes = (delegate* unmanaged[Cdecl]<nint, XmipTopologyNode*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationNodesEntrypoint);
        _links = (delegate* unmanaged[Cdecl]<nint, XmipTopologyLink*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationLinksEntrypoint);
        _run = (delegate* unmanaged[Cdecl]<nint, uint, XmipStr*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationRunEntrypoint);
        _curve = (delegate* unmanaged[Cdecl]<XmipStr, nint*, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.CurveReadEntrypoint);
        _points = (delegate* unmanaged[Cdecl]<nint, XmipMeasurement*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.CurvePointsEntrypoint);
        _curveFree = (delegate* unmanaged[Cdecl]<nint, void>)
            NativeLibrary.GetExport(library, OperateAbi.CurveFreeEntrypoint);
        _kindWords = (delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int>)
            NativeLibrary.GetExport(library, OperateAbi.TopologyKindWordsEntrypoint);
        _originWords = (delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int>)
            NativeLibrary.GetExport(library, OperateAbi.TopologyOriginWordsEntrypoint);
        _patternWords = (delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int>)
            NativeLibrary.GetExport(library, OperateAbi.TopologyPatternWordsEntrypoint);
        _relationWords = (delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int>)
            NativeLibrary.GetExport(library, OperateAbi.TopologyRelationWordsEntrypoint);
        _patternMeaning = (delegate* unmanaged[Cdecl]<int, XmipStr*, int>)
            NativeLibrary.GetExport(library, OperateAbi.TopologyPatternMeaningEntrypoint);
        _relationMeaning = (delegate* unmanaged[Cdecl]<int, XmipStr*, int>)
            NativeLibrary.GetExport(library, OperateAbi.TopologyRelationMeaningEntrypoint);
        _layout = (delegate* unmanaged[Cdecl]<
            nint, XmipStr, XmipStr*, nuint, XmipTopologyPlace*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationLayoutEntrypoint);
        _subscriptions = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationSubscriptionsEntrypoint);
        _eventSubscriptions = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationEventSubscriptionsEntrypoint);
        _deadMessages = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationDeadMessagesEntrypoint);
        _failedMessages = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationFailedMessagesEntrypoint);
        _instances = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationInstancesEntrypoint);
        _fromTo = (delegate* unmanaged[Cdecl]<nint, XmipStr, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.PublicationFromToEntrypoint);
    }

    /// <summary>Section 8's symbols, each of which a runtime must export.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.PublicationReadEntrypoint,
        OperateAbi.PublicationFreeEntrypoint,
        OperateAbi.PublicationHeadEntrypoint,
        OperateAbi.PublicationRecordsEntrypoint,
        OperateAbi.PublicationCountsEntrypoint,
        OperateAbi.PublicationNodesEntrypoint,
        OperateAbi.PublicationLinksEntrypoint,
        OperateAbi.PublicationRunEntrypoint,
        OperateAbi.CurveReadEntrypoint,
        OperateAbi.CurvePointsEntrypoint,
        OperateAbi.CurveFreeEntrypoint,
        OperateAbi.TopologyKindWordsEntrypoint,
        OperateAbi.TopologyOriginWordsEntrypoint,
        OperateAbi.TopologyPatternWordsEntrypoint,
        OperateAbi.TopologyRelationWordsEntrypoint,
        OperateAbi.TopologyPatternMeaningEntrypoint,
        OperateAbi.TopologyRelationMeaningEntrypoint,
        OperateAbi.PublicationLayoutEntrypoint,
        OperateAbi.PublicationSubscriptionsEntrypoint,
        OperateAbi.PublicationEventSubscriptionsEntrypoint,
        OperateAbi.PublicationDeadMessagesEntrypoint,
        OperateAbi.PublicationFailedMessagesEntrypoint,
        OperateAbi.PublicationInstancesEntrypoint,
        OperateAbi.PublicationFromToEntrypoint,
    ];

    /// <summary>
    /// The publication <paramref name="text"/> is, as the runtime reads it —
    /// or null, with the reader's own words in <paramref name="refusal"/>,
    /// when the text is no publication.
    /// </summary>
    public Publication? Read(string text, out string refusal)
    {
        nint handle = Opened(_read, text, out refusal);

        if (handle == 0)
        {
            return null;
        }

        try
        {
            return Copied(handle);
        }
        finally
        {
            unsafe
            {
                _free(handle);
            }
        }
    }

    /// <summary>
    /// The publication a handle another section handed over holds — a
    /// surface's reading (section 28.2) — copied out whole, and the handle
    /// freed: nothing is read a second time.
    /// </summary>
    public Publication Adopt(nint handle)
    {
        try
        {
            return Copied(handle);
        }
        finally
        {
            unsafe
            {
                _free(handle);
            }
        }
    }

    /// <summary>
    /// The points of the curve <paramref name="text"/> is — a node's
    /// throughput over time (ADR-0029), each a measurement at the curve's node
    /// whose window is the instant it was observed — as the runtime reads it;
    /// or null, with the reader's own words in <paramref name="refusal"/>,
    /// when the text is no curve.
    /// </summary>
    public IReadOnlyList<MeasurementRecord>? Curve(string text, out string refusal)
    {
        nint handle = Opened(_curve, text, out refusal);

        if (handle == 0)
        {
            return null;
        }

        // The points are the handle's until it is freed, after the copy.
        unsafe
        {
            try
            {
                return [.. Fill(_points, handle).Select(PublicationEntries.Count)];
            }
            finally
            {
                _curveFree(handle);
            }
        }
    }

    /// <summary>What a topology kind is called — <c>observe::NodeKind</c>'s
    /// word and name. Null for a value the runtime does not define.</summary>
    public TopologyWord? Words(TopologyNodeKind kind)
    {
        return Said(_kindWords, (int)kind);
    }

    /// <summary>What a topology origin is called — <c>observe::Origin</c>'s
    /// word and name. Null for a value the runtime does not define.</summary>
    public TopologyWord? Words(TopologyOrigin origin)
    {
        return Said(_originWords, (int)origin);
    }

    /// <summary>What a communication pattern is called —
    /// <c>observe::Pattern</c>'s word and name. Null for a value the runtime
    /// does not define.</summary>
    public TopologyWord? Words(CommunicationPattern pattern)
    {
        return Said(_patternWords, (int)pattern);
    }

    /// <summary>What a relation is called — <c>observe::Relation</c>'s word
    /// and name: <c>copies-to</c>, <c>copies to</c>. Null for a value the
    /// runtime does not define.</summary>
    public TopologyWord? Words(TopologyRelation relation)
    {
        return Said(_relationWords, (int)relation);
    }

    /// <summary>What a line of a communication pattern means, one sentence —
    /// <c>observe::Pattern::meaning</c>: what the Topology's legend says on
    /// hover (ADR-0052, amendment 2026-12-08). Null for a value the runtime
    /// does not define.</summary>
    public string? Meaning(CommunicationPattern pattern)
    {
        return Meant(_patternMeaning, (int)pattern);
    }

    /// <summary>What a line of a relation means, one sentence —
    /// <c>observe::Relation::meaning</c>. Null for a value the runtime does
    /// not define.</summary>
    public string? Meaning(TopologyRelation relation)
    {
        return Meant(_relationMeaning, (int)relation);
    }

    private static string? Meant(delegate* unmanaged[Cdecl]<int, XmipStr*, int> meaning, int value)
    {
        XmipStr said;

        // A static sentence: it outlives the call.
        unsafe
        {
            return meaning(value, &said) == 0 ? said.Read() : null;
        }
    }

    private static TopologyWord? Said(
        delegate* unmanaged[Cdecl]<int, XmipStr*, XmipStr*, int> words, int value)
    {
        XmipStr word;
        XmipStr name;

        // Static words: they outlive the call.
        unsafe
        {
            return words(value, &word, &name) == 0
                ? new TopologyWord(word.Read(), name.Read())
                : null;
        }
    }

    // A handle from one of section 8's readers, or 0 with the refusal.
    private static nint Opened(
        delegate* unmanaged[Cdecl]<XmipStr, nint*, byte*, nuint, nuint*, int> open,
        string text,
        out string refusal)
    {
        ArgumentNullException.ThrowIfNull(text);

        byte[] bytes = Encoding.UTF8.GetBytes(text);
        byte[] report = new byte[Report];
        nint handle = 0;
        nuint length = 0;
        int status;

        fixed (byte* data = bytes)
        {
            XmipStr source;

            unsafe
            {
                source = new(data, (nuint)bytes.Length);
            }

            fixed (byte* said = report)
            {
                unsafe
                {
                    status = open(source, &handle, said, (nuint)report.Length, &length);
                }
            }

            if (status == (int)XmipStatus.Invalid && length > (nuint)report.Length)
            {
                report = new byte[checked((int)length)];

                fixed (byte* said = report)
                {
                    unsafe
                    {
                        status = open(source, &handle, said, (nuint)report.Length, &length);
                    }
                }
            }
        }

        if (status == (int)XmipStatus.Invalid)
        {
            refusal = Encoding.UTF8.GetString(
                report, 0, (int)Math.Min(length, (nuint)report.Length));
            return 0;
        }

        Check(status);
        refusal = string.Empty;
        return handle;
    }
}
