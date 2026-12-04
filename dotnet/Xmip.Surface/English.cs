using System.Globalization;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// How a surface says things to a person, once (ADR-0052 clause 1): a mood as
/// a word, a rollup, an age, a count, and what the runtime answered when it
/// was asked to start, validate, pause or resume. A mood's word and color
/// name are the runtime's (<c>observe::Health</c>), called here and written
/// nowhere in .NET. A status crosses the
/// boundary as a code; this is the one place it becomes a sentence, so the
/// board, the command and the cmdlet say the same thing about the same code.
/// What is moving, a rate and its number, is <c>English.Rate.cs</c>; what the
/// topology says — what a kind, an origin, a pattern and a relation are
/// called, what passes over a link and what a node is for — is
/// <c>English.Topology.cs</c>.
/// </summary>
public static partial class English
{
    /// <summary>The mood as the word the estate uses, lower case —
    /// <c>observe::Health::word</c>, called in the runtime, so the word a
    /// snapshot publishes and the word a surface prints are one word.
    /// <c>unknown</c> for a value the runtime does not define.</summary>
    public static string Mood(HealthState state)
    {
        return RuntimeLibrary.Rules.Word(state) ?? "unknown";
    }

    /// <summary>A counted kind as the word the estate uses, lower case —
    /// <c>observe::Counted::word</c>, called in the runtime, so the word a
    /// publication writes and the word a command names a figure by are one
    /// word. <c>unknown</c> for a value the runtime does not define.</summary>
    public static string Kind(Counted counted)
    {
        return RuntimeLibrary.Rules.CountedWord(counted) ?? "unknown";
    }

    /// <summary>What a counted kind's figure means, in one sentence: the
    /// tooltip every surface gives the figure, and what a text surface says
    /// beside it — <c>observe::Figure</c>'s description, called in the
    /// runtime (ADR-0076 clause 5). Empty for a value the runtime does not
    /// define.</summary>
    public static string Meaning(Counted counted)
    {
        return RuntimeLibrary.Rules.Meaning(counted) ?? string.Empty;
    }

    /// <summary>What a mood means, in one sentence: the tooltip every surface
    /// gives the mood beside its evidence, and what a text surface says
    /// beside it — <c>observe::Health::meaning</c>, called in the runtime.
    /// Empty where no health was recorded, or for a value the runtime does
    /// not define.</summary>
    public static string Meaning(HealthState? state)
    {
        return state is { } recorded
            ? RuntimeLibrary.Rules.Meaning(recorded) ?? string.Empty
            : string.Empty;
    }

    /// <summary>The tooltip a screen gives a mood: what it means
    /// (<see cref="Meaning(HealthState?)"/>), then its evidence on a line of
    /// its own where there is any (ui-style.md section 1).</summary>
    public static string MoodTooltip(HealthState? state, string? evidence)
    {
        string meaning = Meaning(state);

        // One alone where the other is empty, else both, a line each.
        return string.IsNullOrEmpty(evidence) || meaning.Length == 0
            ? meaning + evidence
            : $"{meaning}\n{evidence}";
    }

    /// <summary>A value as a person reads it, or an em dash where the
    /// publisher said none.</summary>
    public static string Value(string? value)
    {
        return Words.Text(OperateAbi.Text.Value, value ?? string.Empty);
    }

    /// <summary>A fraction of one as a whole percentage, clamped to its
    /// range.</summary>
    public static string Percent(double value)
    {
        return string.Create(
            CultureInfo.InvariantCulture, $"{Math.Clamp(value, 0D, 1D):P0}");
    }

    /// <summary>The mood a word names, or null when it names none —
    /// <c>observe::Health::named</c>, for a surface reading a published
    /// snapshot.</summary>
    public static HealthState? MoodOf(string? word)
    {
        return word is null ? null : RuntimeLibrary.Rules.Named(word);
    }

    /// <summary>
    /// The color a surface paints a mood in, by name (ADR-0041) —
    /// <c>observe::Health::color</c>, called in the runtime. The name is the
    /// estate's — the stylesheet's tokens carry the same names, and a console
    /// picks its nearest color from the word — so the board and the prompt
    /// cannot paint one mood two ways (ADR-0052 clause 1). A mood the runtime
    /// does not define is muted.
    /// </summary>
    public static string Color(HealthState state)
    {
        return RuntimeLibrary.Rules.Color(state) ?? "muted";
    }

    /// <summary>A mood that may be absent as a word: <see cref="Mood(HealthState)"/>,
    /// or <c>nothing recorded</c> where no health was recorded — a row that
    /// has figures and no health, a rollup over no leaves.</summary>
    public static string Mood(HealthState? state)
    {
        return state is { } recorded
            ? Mood(recorded)
            : Words.Phrase(OperateAbi.Phrase.NothingRecorded);
    }

    /// <summary>The rollup over a set of leaves as a word: <c>fine</c>,
    /// <c>holding</c>, or <c>nothing recorded</c> when there are none.</summary>
    public static string Rollup(IEnumerable<HealthRecord> records)
    {
        return Mood(ScopeTree.Rollup(records));
    }

    /// <summary>How long ago something was observed, as a person reads it.</summary>
    public static string Age(DateTimeOffset observed)
    {
        return Age(observed, DateTimeOffset.UtcNow);
    }

    /// <summary>How long before <paramref name="now"/> something was observed.</summary>
    public static string Age(DateTimeOffset observed, DateTimeOffset now)
    {
        return Words.Age(observed, now);
    }

    /// <summary>A figure as a person reads it: thousands separated, and a
    /// dash — never a zero — when the publisher has not published it
    /// (ADR-0052, amendment 2026-09-14). The one spelling the board, the
    /// topology inspector and <c>xmip</c> give a count.</summary>
    public static string Figure(ulong? value)
    {
        return Words.Figure(value);
    }

    /// <summary>The six figures on one line, in the order every surface says
    /// them, an unpublished one a dash: what <c>xmip</c> prints beside a
    /// row and the web's drill beside a branch.</summary>
    public static string Figures(Figures figures)
    {
        ArgumentNullException.ThrowIfNull(figures);

        return Words.FiguresLine(
        [
            figures.Streams, figures.Messages, figures.Journeys, figures.Bytes,
            figures.Retrying, figures.Failed,
        ]);
    }

    /// <summary>The pressure on what a node bounds on one line, each
    /// published figure as its word and its figure, nothing for one
    /// unpublished: what <c>xmip</c> and the cmdlet print beneath a row's six
    /// figures.</summary>
    public static string Pressure(PressureFigures pressure)
    {
        ArgumentNullException.ThrowIfNull(pressure);

        return Words.PressureLine(pressure.Values);
    }

    /// <summary>What a surface says of a scope it holds nothing at, naming
    /// where it looked: the command line and the cmdlet say the same.</summary>
    public static string NothingAt(string scope, string source)
    {
        return Words.Sentence(OperateAbi.Sentence.NothingAt, scope, source);
    }

    /// <summary>What a surface says of a scope with nothing directly beneath
    /// it, naming where it looked.</summary>
    public static string NothingBeneath(string scope, string source)
    {
        return Words.Sentence(OperateAbi.Sentence.NothingBeneath, scope, source);
    }

    /// <summary>What a surface says of a scope with no figure published at
    /// it, naming where it looked.</summary>
    public static string NothingMeasured(string scope, string source)
    {
        return Words.Sentence(OperateAbi.Sentence.NothingMeasured, scope, source);
    }

    /// <summary>What a surface says when it has no audit to read: no audit
    /// directory is stated, so its program's records went to the operating
    /// system's log (<see cref="AuditRead.File"/> is empty).</summary>
    public static string NoAuditDirectory()
    {
        return Words.Phrase(OperateAbi.Phrase.NoAuditDirectory);
    }

    /// <summary>A record's time as written (<see cref="AuditEntry.At"/>, RFC
    /// 3339 to the nanosecond) to the second, its zone kept: what a table's
    /// column shows, where the fraction would only widen it.</summary>
    public static string ToTheSecond(string at)
    {
        ArgumentNullException.ThrowIfNull(at);

        return Words.Text(OperateAbi.Text.ToTheSecond, at);
    }

    /// <summary>The audit capability's refusal of a query, as it said it:
    /// the REFUSED sentence <see cref="ProgramAudit.Read"/> threw, without the
    /// parameter name .NET appends to an argument's message.</summary>
    public static string Refusal(ArgumentException refused)
    {
        ArgumentNullException.ThrowIfNull(refused);

        return refused.ParamName is { } name
            ? refused.Message.Replace($" (Parameter '{name}')", string.Empty,
                StringComparison.Ordinal)
            : refused.Message;
    }

    /// <summary>A stage of the message path as a person reads it —
    /// <c>Receive</c>, <c>Work Process</c>, <c>Send</c> — from the runtime's
    /// stage word (<see cref="ScopeTree.Stages"/>): <c>node::Stage::title</c>,
    /// called in the runtime, never a bare Process (ADR-0027, amendment
    /// 2026-11-11). The word itself where it is no stage.</summary>
    public static string Stage(string stage)
    {
        ArgumentException.ThrowIfNullOrEmpty(stage);

        return RuntimeLibrary.Rules.Title(stage) ?? stage;
    }

    /// <summary>What the Work Process card adds while the process stage holds
    /// Subscriptions alone (<see cref="IOperatorSurface.NoWorkProcessPlaced"/>;
    /// ADR-0052, amendment 2026-11-11).</summary>
    public static string NoWorkProcess => Words.Phrase(OperateAbi.Phrase.NoWorkProcess);

    /// <summary>A byte count scaled to the unit a person reads.</summary>
    public static string Bytes(ulong value)
    {
        return value switch
        {
            >= 1_000_000_000 => Scaled(value / 1_000_000_000.0, "GB"),
            >= 1_000_000 => Scaled(value / 1_000_000.0, "MB"),
            >= 1_000 => Scaled(value / 1_000.0, "kB"),
            _ => $"{value} B",
        };
    }

    /// <summary>What the runtime said when asked to plan a node from a saved
    /// configuration: read, validated and its plan published — nothing runs
    /// (<c>xmip_start_v1</c>), which the sentence says.</summary>
    public static string Planned(string configurationPath, XmipStatus status)
    {
#pragma warning disable IDE0072 // extensible: a module may add values
        return status switch
#pragma warning restore IDE0072
        {
            XmipStatus.Ok => $"planned {configurationPath}: validated and published, not running",
            XmipStatus.Unsupported =>
                $"this runtime does not export {OperateAbi.StartEntrypoint}",
            _ => $"{configurationPath} refused: {Explain(status)}; the health tree says why",
        };
    }

    /// <summary>What the runtime said when asked to validate a configuration
    /// document without starting it.</summary>
    public static string Validated(string configurationPath, ValidationRecord answer)
    {
        ArgumentNullException.ThrowIfNull(answer);

        return Words.Validated(configurationPath, (int)answer.Status, answer.Problems);
    }

    /// <summary>What the runtime said when asked to pause a scope.</summary>
    public static string Paused(string scope, XmipStatus status)
    {
        return status == XmipStatus.Ok
            ? $"paused {scope}"
            : $"nothing to pause at {scope} ({Explain(status)})";
    }

    /// <summary>What the runtime said when asked to resume a scope.</summary>
    public static string Resumed(string scope, XmipStatus status)
    {
        return status == XmipStatus.Ok
            ? $"resumed {scope}"
            : $"nothing to resume at {scope} ({Explain(status)})";
    }

    /// <summary>One line an operator can read for a status:
    /// <c>abi::status_meaning</c>'s, asked of the runtime.</summary>
    public static string Explain(XmipStatus status)
    {
        return Words.Meaning((int)status).Meaning;
    }

    // What a surface says, written once in Rust (xmip_operate.h section 28.3).
    private static RuntimeWords Words => RuntimeLibrary.Rules.Sentences;

    private static string Scaled(double value, string unit)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{value:F1} {unit}");
    }
}
