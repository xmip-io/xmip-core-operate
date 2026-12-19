using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 8 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: a
/// publication — the file a node or a roll publishes its snapshot to — read by
/// the runtime's one reader, <c>observe::Publication</c>, and a curve — the
/// history file beside it — by <c>observe::Curve</c> (<see cref="TryCurve"/>). A
/// surface that reads a file hands the text here and gets a
/// <see cref="Publication"/> back; the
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
    // A reader's report, a parser's sentence, is this long or less, nearly
    // always.
    private const int Report = 1024;

    internal PublicationReader()
    {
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
        OperateAbi.PublicationLinkTrafficEntrypoint,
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
    /// The publication <paramref name="text"/> is, as the runtime reads it,
    /// in <paramref name="publication"/>; or false, with the reader's own
    /// words in <paramref name="refusal"/>, when the text is no publication.
    /// </summary>
    public bool TryRead(
        string text,
        [NotNullWhen(true)] out Publication? publication,
        [NotNullWhen(false)] out string? refusal)
    {
        publication = null;

        if (!TryOpen(
            text,
            static (state, report, out needed) => RuntimeExports.PublicationRead(
                state.Text, out state.Handle[0], report, (nuint)report.Length, out needed),
            out PublicationHandle? opened,
            out refusal))
        {
            return false;
        }

        using (opened)
        {
            publication = Copied(opened);
        }

        return true;
    }

    /// <summary>
    /// The publication a handle another section handed over holds — a
    /// surface's reading (section 28.2) — copied out whole, and the handle
    /// freed: nothing is read a second time.
    /// </summary>
    public Publication Adopt(nint handle)
    {
        using PublicationHandle publication = new(handle);

        return Copied(publication);
    }

    /// <summary>
    /// The points of the curve <paramref name="text"/> is — a node's
    /// throughput over time (ADR-0029), each a measurement at the curve's node
    /// whose window is the instant it was observed — as the runtime reads it,
    /// in <paramref name="points"/>; or false, with the reader's own words in
    /// <paramref name="refusal"/>, when the text is no curve.
    /// </summary>
    public bool TryCurve(
        string text,
        [NotNullWhen(true)] out IReadOnlyList<MeasurementRecord>? points,
        [NotNullWhen(false)] out string? refusal)
    {
        points = null;

        if (!TryOpen(
            text,
            static (state, report, out needed) => RuntimeExports.CurveRead(
                state.Text, out state.Handle[0], report, (nuint)report.Length, out needed),
            out CurveHandle? curve,
            out refusal))
        {
            return false;
        }

        // The points are the handle's until it is freed, after the copy.
        using (curve)
        {
            XmipMeasurement[] read = Fill<CurveHandle, XmipMeasurement>(
                curve,
                static (handle, into, out count) =>
                    RuntimeExports.CurvePoints(handle, into, (nuint)into.Length, out count));

            unsafe
            {
                points = [.. read.Select(PublicationEntries.Count)];
            }
        }

        return true;
    }

    /// <summary>What a topology kind is called — <c>observe::NodeKind</c>'s
    /// word and name. Null for a value the runtime does not define.</summary>
    public TopologyWord? Words(TopologyNodeKind kind)
    {
        return Said(
            RuntimeExports.TopologyKindWords(kind, out XmipStr word, out XmipStr name), word, name);
    }

    /// <summary>What a topology origin is called — <c>observe::Origin</c>'s
    /// word and name. Null for a value the runtime does not define.</summary>
    public TopologyWord? Words(TopologyOrigin origin)
    {
        return Said(
            RuntimeExports.TopologyOriginWords(origin, out XmipStr word, out XmipStr name),
            word,
            name);
    }

    /// <summary>What a communication pattern is called —
    /// <c>observe::Pattern</c>'s word and name. Null for a value the runtime
    /// does not define.</summary>
    public TopologyWord? Words(CommunicationPattern pattern)
    {
        return Said(
            RuntimeExports.TopologyPatternWords(pattern, out XmipStr word, out XmipStr name),
            word,
            name);
    }

    /// <summary>What a relation is called — <c>observe::Relation</c>'s word
    /// and name: <c>copies-to</c>, <c>copies to</c>. Null for a value the
    /// runtime does not define.</summary>
    public TopologyWord? Words(TopologyRelation relation)
    {
        return Said(
            RuntimeExports.TopologyRelationWords(relation, out XmipStr word, out XmipStr name),
            word,
            name);
    }

    /// <summary>What a line of a communication pattern means, one sentence —
    /// <c>observe::Pattern::meaning</c>: what the Topology's legend says on
    /// hover (ADR-0052, amendment 2026-12-08). Null for a value the runtime
    /// does not define.</summary>
    public string? Meaning(CommunicationPattern pattern)
    {
        return Meant(RuntimeExports.TopologyPatternMeaning(pattern, out XmipStr said), said);
    }

    /// <summary>What a line of a relation means, one sentence —
    /// <c>observe::Relation::meaning</c>. Null for a value the runtime does
    /// not define.</summary>
    public string? Meaning(TopologyRelation relation)
    {
        return Meant(RuntimeExports.TopologyRelationMeaning(relation, out XmipStr said), said);
    }

    // A static sentence: it outlives the call.
    private static string? Meant(XmipStatus status, XmipStr said)
    {
        unsafe
        {
            return status == XmipStatus.Ok ? said.Read() : null;
        }
    }

    // Static words: they outlive the call.
    private static TopologyWord? Said(XmipStatus status, XmipStr word, XmipStr name)
    {
        unsafe
        {
            return status == XmipStatus.Ok ? new TopologyWord(word.Read(), name.Read()) : null;
        }
    }

    // A handle from one of section 8's readers, or null with the reader's
    // report; a longer report is asked again.
    private static bool TryOpen<THandle>(
        string text,
        NativeAnswer.Asking<Opening<THandle>, byte> open,
        [NotNullWhen(true)] out THandle? opened,
        [NotNullWhen(false)] out string? refusal)
        where THandle : SafeHandle
    {
        ArgumentNullException.ThrowIfNull(text);

        opened = null;
        Opening<THandle> opening = new() { Text = text, Handle = new(ref opened) };
        refusal = NativeAnswer.Ask<Opening<THandle>, string?>(
            opening,
            Report,
            open,
            static (_, status, report) =>
            {
                if (status == XmipStatus.Invalid)
                {
                    return Encoding.UTF8.GetString(report);
                }

                Check(status);
                return null;
            });

        if (refusal is null && opened is not null)
        {
            return true;
        }

        opened?.Dispose();
        opened = null;
        refusal ??= "the runtime's reader answered no handle";
        return false;
    }

    // What a reader is asked with, and where the handle it opens is put.
    private readonly ref struct Opening<THandle>
        where THandle : SafeHandle
    {
        internal string Text { get; init; }
        internal Span<THandle?> Handle { get; init; }
    }
}
