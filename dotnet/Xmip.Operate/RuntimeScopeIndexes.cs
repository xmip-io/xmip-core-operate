using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>Section 28.1 of <c>include/xmip_operate.h</c>: a publication's
/// scope tree, built once and asked by scope, every record answered by its
/// place in what it was built from — <c>operate::surface::scope_index</c>,
/// the one every surface reads (ADR-0052, amendment 2026-11-18).</summary>
public sealed partial class RuntimeScopeIndexes
{
    // The scopes directly beneath one fit this many first; more are asked
    // again at their count.
    private const int Beneath = 32;

    // What a scope's UTF-8 is in practice, held on the stack; a longer one
    // goes to the pinned heap (HeldUtf8).
    private const int Scoped = 512;

    internal RuntimeScopeIndexes()
    {
    }

    /// <summary>The symbols it binds, each of which a runtime exports, its
    /// remote build too.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.ScopeIndexBuildEntrypoint,
        OperateAbi.ScopeIndexFreeEntrypoint,
        OperateAbi.ScopeIndexFactsEntrypoint,
        OperateAbi.ScopeIndexPlacedEntrypoint,
        OperateAbi.ScopeIndexChildrenEntrypoint,
        OperateAbi.ScopeIndexListEntrypoint,
        OperateAbi.ScopeIndexLabelEntrypoint,
        OperateAbi.ScopeIndexWorstAtStageEntrypoint,
        OperateAbi.ScopeIndexMeasureEntrypoint,
        OperateAbi.ScopeIndexCapabilitiesEntrypoint,
        OperateAbi.ScopeIndexSelectEntrypoint,
        OperateAbi.ScopeRelativeEntrypoint,
        OperateAbi.FiguresSumEntrypoint,
    ];

    /// <summary>
    /// The tree <paramref name="records"/> and <paramref name="counts"/>
    /// make, each record keeping its place; said to be
    /// <paramref name="revision"/> of <paramref name="source"/>.
    /// </summary>
    public ScopeIndexHandle Build(
        IReadOnlyList<HealthRecord> records,
        IReadOnlyList<(string Scope, Counted Counted, ulong Value, DateTimeOffset? Observed)>
            counts,
        ulong revision,
        string source)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(counts);
        ArgumentNullException.ThrowIfNull(source);

        XmipStatus status = RuntimeExports.ScopeIndexBuild(
            records,
            (nuint)records.Count,
            counts,
            (nuint)counts.Count,
            revision,
            source,
            out ScopeIndexHandle index);

        if (status != XmipStatus.Ok)
        {
            index.Dispose();
            Check(status);
        }

        return index;
    }

    /// <summary>An index the runtime handed over, held from now on (section
    /// 28.2's surfaces hand theirs).</summary>
    public ScopeIndexHandle Adopt(nint index)
    {
        return new ScopeIndexHandle(index);
    }

    /// <summary>What <paramref name="index"/> is: its revision, how many
    /// records and scopes, when its newest figure was observed and its
    /// source.</summary>
    public (ulong Revision, int Leaves, int Scopes, DateTimeOffset? Observed, string Source)
        Facts(ScopeIndexHandle index)
    {
        ArgumentNullException.ThrowIfNull(index);

        Check(RuntimeExports.ScopeIndexFacts(index, out XmipScopeIndexFacts facts));

        string source;

        // The source is the index's own text, good while it is held.
        unsafe
        {
            source = facts.Source.Read();
        }

        GC.KeepAlive(index);
        return (
            facts.Revision,
            checked((int)facts.Leaves),
            checked((int)facts.Scopes),
            facts.Observed != 0 ? Operator.FromNanos(facts.ObservedUnixNanos) : null,
            source);
    }

    /// <summary><paramref name="scope"/> as <paramref name="index"/> holds
    /// it, or null where it holds no such scope.</summary>
    public ScopePlacement? Placed(ScopeIndexHandle index, string scope)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(scope);

        XmipStatus status = RuntimeExports.ScopeIndexPlaced(
            index, scope, out XmipScopePlaced placed);

        if (status == XmipStatus.NotFound)
        {
            return null;
        }

        Check(status);
        ScopePlacement copied = Copied(placed);
        GC.KeepAlive(index);
        return copied;
    }

    /// <summary>The scopes directly beneath <paramref name="scope"/>, worst
    /// first; none beneath a scope the tree lacks.</summary>
    public IReadOnlyList<ScopePlacement> Children(ScopeIndexHandle index, string scope)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(scope);

        return NativeAnswer.Ask<(ScopeIndexHandle Index, string Scope), XmipScopePlaced,
            ScopePlacement[]>(
            (index, scope),
            Beneath,
            static (asked, into, out length) => RuntimeExports.ScopeIndexChildren(
                asked.Index, asked.Scope, into, (nuint)into.Length, out length),
            static (asked, status, placed) =>
            {
                Check(status);

                ScopePlacement[] children = new ScopePlacement[placed.Length];

                for (int at = 0; at < children.Length; at++)
                {
                    children[at] = Copied(placed[at]);
                }

                // Each placed scope borrows from the index until copied.
                GC.KeepAlive(asked.Index);
                return children;
            });
    }

    // The one copy of a placed scope out of the index.
    private static ScopePlacement Copied(in XmipScopePlaced placed)
    {
        int[] leaves;
        string scope;
        string label;
        string stage;

        unsafe
        {
            // Places are counted from 0 and fit an int (ScopePlacement).
            leaves = new ReadOnlySpan<int>((int*)placed.Leaves, checked((int)placed.LeavesLen))
                .ToArray();
            scope = placed.Scope.Read();
            label = placed.Label.Read();
            stage = placed.Stage.Read();
        }

        ReadOnlySpan<ulong> values =
        [
            placed.Streams, placed.Messages, placed.Journeys,
            placed.Bytes, placed.Retrying, placed.Failed,
        ];
        ulong?[] sums = new ulong?[values.Length];

        // Each kind's bit says whether it was published.
        for (int kind = 0; kind < values.Length; kind++)
        {
            sums[kind] = (placed.Published & (1 << kind)) != 0 ? values[kind] : null;
        }

        return new ScopePlacement(
            scope,
            label,
            leaves,
            placed.Own,
            placed.Mood < 0 ? null : (HealthState)placed.Mood,
            placed.RowMood < 0 ? null : (HealthState)placed.RowMood,
            placed.IsLeaf != 0,
            placed.IsContainer != 0,
            placed.BeginsStage != 0,
            stage,
            sums);
    }

    /// <summary>A time as the header carries one, nanoseconds since the Unix
    /// epoch, held at the most a 64-bit count says for a time beyond it.</summary>
    public static long UnixNanos(DateTimeOffset at)
    {
        long ticks = (at - DateTimeOffset.UnixEpoch).Ticks;

        return ticks > long.MaxValue / 100 ? long.MaxValue
            : ticks < long.MinValue / 100 ? long.MinValue
            : ticks * 100;
    }

    // A status that means a defect, the caller's or the runtime's.
    private static void Check(XmipStatus status)
    {
        if (status != XmipStatus.Ok)
        {
            throw new InvalidOperationException(
                $"the runtime answered a scope tree with {status}");
        }
    }
}
