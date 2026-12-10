using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// What a scope tree answers besides a scope — a list, a label, the worst on
// a stage, one figure, every declaration, what a pattern selects — and the
// tree's composed rules: a scope's relatives and figures summed.
public sealed partial class RuntimeScopeIndexes
{
    // A list fits this many words first; a longer one is asked again at its
    // count.
    private const int Listing = 32;

    // Every declaration, what a pattern selects, or a relative fits this
    // first; a longer answer is asked again at its length.
    private const int Answered = 512;

    /// <summary>One of the index's lists, in ordinal order: where the stage
    /// <paramref name="argument"/> begins
    /// (<see cref="OperateAbi.ScopeListStageScopes"/>), the names beneath the
    /// root (<see cref="OperateAbi.ScopeListNodes"/>), what the pattern
    /// <paramref name="argument"/> matches
    /// (<see cref="OperateAbi.ScopeListMatching"/>), or each scope of the kind
    /// configured at the stage <paramref name="argument"/>
    /// (<see cref="OperateAbi.ScopeListConfigured"/>).</summary>
    public IReadOnlyList<string> List(ScopeIndexHandle index, uint which, string argument)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(argument);

        return NativeAnswer.Ask<(ScopeIndexHandle Index, uint Which, string Argument), XmipStr,
            string[]>(
            (index, which, argument),
            Listing,
            static (asked, into, out length) => RuntimeExports.ScopeIndexList(
                asked.Index, asked.Which, asked.Argument, into, (nuint)into.Length, out length),
            static (asked, status, listed) =>
            {
                Check(status);

                // Each word is the index's own text, good while it is held.
                string[] words;

                unsafe
                {
                    words = PublicationEntries.Words(listed);
                }

                GC.KeepAlive(asked.Index);
                return words;
            });
    }

    /// <summary>What a person reads <paramref name="scope"/> as.</summary>
    public string Label(ScopeIndexHandle index, string scope)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(scope);

        // Where the tree lacks the scope, its label is the scope's own text:
        // its bytes are held here until read.
        scoped ReadOnlySpan<byte> held;

        unsafe
        {
            held = HeldUtf8.Of(scope, stackalloc byte[Scoped]);
        }

        Check(RuntimeExports.ScopeIndexLabel(index, held, out XmipStr label));

        string read;

        // The index's text, static, or the held scope's: each good here.
        unsafe
        {
            read = label.Read();
        }

        GC.KeepAlive(index);
        return read;
    }

    /// <summary>The place of the worst record on the stage
    /// <paramref name="stage"/>, -1 for none.</summary>
    public long WorstAtStage(ScopeIndexHandle index, string stage)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(stage);

        Check(RuntimeExports.ScopeIndexWorstAtStage(index, stage, out long place));
        return place;
    }

    /// <summary>One figure at <paramref name="scope"/> as a measurement, or
    /// null where nothing of that kind is counted there.</summary>
    public MeasurementRecord? Measure(
        ScopeIndexHandle index, string scope, Counted counted, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(scope);

        XmipStatus status = RuntimeExports.ScopeIndexMeasure(
            index, scope, (int)counted, UnixNanos(now), out XmipMeasurement measured);

        if (status == XmipStatus.NotFound)
        {
            return null;
        }

        Check(status);
        return new MeasurementRecord(
            scope,
            counted,
            measured.Value,
            Operator.FromNanos(measured.WindowStartUnixNanos),
            Operator.FromNanos(measured.WindowEndUnixNanos),
            Operator.FromNanos(measured.ObservedUnixNanos));
    }

    /// <summary>What each node declared by its last capability record, as the
    /// header's JSON array.</summary>
    public string Capabilities(ScopeIndexHandle index)
    {
        ArgumentNullException.ThrowIfNull(index);

        return NativeAnswer.Ask(
            index,
            Answered,
            static (asked, into, out length) => RuntimeExports.ScopeIndexCapabilities(
                asked, into, (nuint)into.Length, out length),
            static (_, status, json) =>
            {
                Check(status);
                return Encoding.UTF8.GetString(json);
            });
    }

    /// <summary>What <paramref name="pattern"/> selects among the index's
    /// scopes, as the header's JSON, in <paramref name="selected"/>; false
    /// with the refusal, naming <paramref name="source"/>, where a wildcard
    /// matches nothing.</summary>
    public bool TrySelect(
        ScopeIndexHandle index,
        string pattern,
        string source,
        [NotNullWhen(true)] out string? selected,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(source);

        (XmipStatus status, string said) = NativeAnswer.Ask(
            (Index: index, Pattern: pattern, Source: source),
            Answered,
            static (asked, into, out length) => RuntimeExports.ScopeIndexSelect(
                asked.Index, asked.Pattern, asked.Source, into, (nuint)into.Length, out length),
            static (_, status, json) => (status, Encoding.UTF8.GetString(json)));

        if (status == XmipStatus.NotFound)
        {
            selected = null;
            refusal = said;
            return false;
        }

        Check(status);
        selected = said;
        refusal = null;
        return true;
    }

    /// <summary><paramref name="scope"/>'s parent
    /// (<see cref="OperateAbi.ScopeRelativeParent"/>), its node's own scope
    /// (<see cref="OperateAbi.ScopeRelativeNodeScope"/>) or its name
    /// (<see cref="OperateAbi.ScopeRelativeName"/>).</summary>
    public string Relative(string scope, uint which)
    {
        ArgumentNullException.ThrowIfNull(scope);

        return NativeAnswer.Ask(
            (Scope: scope, Which: which),
            Answered,
            static (asked, into, out length) => RuntimeExports.ScopeRelative(
                asked.Scope, asked.Which, into, (nuint)into.Length, out length),
            static (_, status, relative) =>
            {
                Check(status);
                return Encoding.UTF8.GetString(relative);
            });
    }

    /// <summary><paramref name="parts"/> summed: a kind no part published
    /// stays unpublished, the newest observed wins.</summary>
    public XmipFigures Sum(ReadOnlySpan<XmipFigures> parts)
    {
        Check(RuntimeExports.FiguresSum(parts, (nuint)parts.Length, out XmipFigures sum));
        return sum;
    }
}
