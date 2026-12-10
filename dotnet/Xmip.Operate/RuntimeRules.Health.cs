using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 7's mood and counted rules: a mood's word, color and meaning, its
// parse, the worst-first order, the rollup, and a counted kind's word and
// meaning. Every word answered is the library's static text.
public sealed partial class RuntimeRules
{
    /// <summary>The mood as the word the estate uses, lower case —
    /// <c>observe::Health::word</c>. Null for a value the runtime does not
    /// define.</summary>
    public string? Word(HealthState state)
    {
        return Said(RuntimeExports.HealthWord(state, out XmipStr word), word);
    }

    /// <summary>The name of the color a surface paints a mood in (ADR-0041) —
    /// <c>observe::Health::color</c>. Null for a value the runtime does not
    /// define.</summary>
    public string? Color(HealthState state)
    {
        return Said(RuntimeExports.HealthColor(state, out XmipStr color), color);
    }

    /// <summary>What a mood means, in one sentence — the tooltip a surface
    /// gives it beside its evidence, <c>observe::Health::meaning</c>. Null for
    /// a value the runtime does not define.</summary>
    public string? Meaning(HealthState state)
    {
        return Said(RuntimeExports.HealthMeaning(state, out XmipStr meaning), meaning);
    }

    /// <summary>The mood a word names, exactly — <c>observe::Health::named</c>.
    /// Null when it names none.</summary>
    public HealthState? Named(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        return RuntimeExports.HealthNamed(word, out HealthState state) == XmipStatus.Ok
            ? state
            : null;
    }

    /// <summary>
    /// Many records in the worst-first order, in one call —
    /// <c>observe::Standing::worst_first</c>: the positions the records hold
    /// in <paramref name="records"/>, the worst record's first, equals in the
    /// order they came. What a surface orders a whole publication by.
    /// </summary>
    public int[] WorstFirst(IReadOnlyList<HealthRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        if (records.Count == 0)
        {
            return [];
        }

        // Every scope encoded once, end to end in one array on the pinned
        // heap, each entry borrowing its own span of it for the one call: no
        // marshaller lays out an array of entries that each carry text.
        int[] starts = new int[records.Count + 1];
        byte[] text;

        // Every byte is written by the encoder before the call reads it.
        unsafe
        {
            text = GC.AllocateUninitializedArray<byte>(
                records.Sum(record => Encoding.UTF8.GetByteCount(record.Scope)), pinned: true);
        }

        for (int at = 0; at < records.Count; at++)
        {
            starts[at + 1] = starts[at]
                + Encoding.UTF8.GetBytes(records[at].Scope, text.AsSpan(starts[at]));
        }

        XmipHealthEntry[] entries = new XmipHealthEntry[records.Count];
        nuint[] order = new nuint[records.Count];

        // The pinned heap never moves the array, so each borrow stays good
        // after the fixed statement until the call has read it.
        unsafe
        {
            fixed (byte* scopes = text)
            {
                for (int at = 0; at < entries.Length; at++)
                {
                    entries[at] = new XmipHealthEntry
                    {
                        Scope = new XmipStr(
                            scopes + starts[at], (nuint)(starts[at + 1] - starts[at])),
                        Health = (int)records[at].State,
                        Severity = records[at].Severity,
                    };
                }
            }
        }

        Check(RuntimeExports.HealthOrder(entries, (nuint)entries.Length, order));
        GC.KeepAlive(text);
        return [.. order.Select(position => checked((int)position))];
    }

    /// <summary>What a parent shows when <paramref name="worst"/> is the worst
    /// mood beneath it — <c>observe::Health::rolled</c>: Fine or Holding
    /// (ADR-0041).</summary>
    public HealthState Rolled(HealthState worst)
    {
        Check(RuntimeExports.HealthRolled(worst, out HealthState rolled));
        return rolled;
    }

    /// <summary>A counted kind as the word the estate uses —
    /// <c>observe::Counted::word</c>. Null for a value the runtime does not
    /// define.</summary>
    public string? CountedWord(Counted counted)
    {
        return Said(RuntimeExports.CountedWord(counted, out XmipStr word), word);
    }

    /// <summary>What a counted kind's figure means, in one sentence — the
    /// tooltip a surface gives it, <c>observe::Figure</c>'s description.
    /// Null for a value the runtime does not define.</summary>
    public string? Meaning(Counted counted)
    {
        return Said(RuntimeExports.CountedMeaning(counted, out XmipStr meaning), meaning);
    }

    // A word the library keeps, read where Ok answered it; null for a value
    // the runtime does not define.
    private static string? Said(XmipStatus status, XmipStr word)
    {
        unsafe
        {
            return status == XmipStatus.Ok ? word.Read() : null;
        }
    }
}
