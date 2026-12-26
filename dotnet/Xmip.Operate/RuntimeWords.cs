using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>Section 28.3 of <c>include/xmip_operate.h</c>: what a surface
/// says and how it orders a list, each word written once in Rust and asked
/// for here by every .NET surface (ADR-0052, amendment 2026-11-18). The fixed
/// words — the phrases, the act words, the outcomes' words and each list's
/// columns — are read once, when the library loads; a sentence is asked for
/// when it is said.</summary>
public sealed partial class RuntimeWords
{
    // A figure or a sentence is this long or less, nearly always.
    private const int Short = 256;

    // A list sorts by this many columns or fewer.
    private const int Columned = 16;

    private readonly string[] _phrases;
    private readonly string[] _outcomeWords;
    private readonly string[][] _columns;

    internal RuntimeWords()
    {
        // One entry for each value the header defines, in its order: three
        // fixed numbers here once left the fourth list, Instances, past the
        // end.
        _phrases = [.. Enum.GetValues<Phrase>().Select(Word)];
        _outcomeWords =
        [
            ActOutcome(XmipStatus.Ok).Word,
            ActOutcome(XmipStatus.Again).Word,
            ActOutcome(XmipStatus.Invalid).Word,
            ActOutcome(XmipStatus.Truncated).Word,
        ];
        _columns = [.. Enum.GetValues<NounList>().Select(Listed)];
        Current = this;
    }

    /// <summary>The words of the library this process loaded last: what a
    /// binding with no rules of its own at hand — a status's meaning in a
    /// refusal — says by.</summary>
    internal static RuntimeWords? Current { get; private set; }

    /// <summary>The symbols it binds, each of which a runtime exports, its
    /// remote build too.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.PhraseEntrypoint,
        OperateAbi.ActOutcomeEntrypoint,
        OperateAbi.StatusMeaningEntrypoint,
        OperateAbi.BoundariesEntrypoint,
        OperateAbi.SentenceEntrypoint,
        OperateAbi.ActSaidEntrypoint,
        OperateAbi.AgeEntrypoint,
        OperateAbi.FigureEntrypoint,
        OperateAbi.FiguresLineEntrypoint,
        OperateAbi.PressureLineEntrypoint,
        OperateAbi.TextEntrypoint,
        OperateAbi.WhoEntrypoint,
        OperateAbi.ValidatedEntrypoint,
        OperateAbi.RunSaidEntrypoint,
        OperateAbi.CapabilitySaidEntrypoint,
        OperateAbi.ClusterSaidEntrypoint,
        OperateAbi.ListQueryEntrypoint,
        OperateAbi.ListColumnsEntrypoint,
        OperateAbi.ListWordsEntrypoint,
    ];

    /// <summary>The phrase <paramref name="which"/> names.</summary>
    public string Phrase(Phrase which)
    {
        return _phrases[(int)which];
    }

    /// <summary>The word of the outcome <paramref name="outcome"/>:
    /// <c>taken</c>, <c>asked</c>, <c>refused</c>, <c>uncertain</c>.</summary>
    public string OutcomeWord(Acted outcome)
    {
        return _outcomeWords[(int)outcome];
    }

    /// <summary>The columns the list <paramref name="list"/> sorts by, its
    /// first the default.</summary>
    public IReadOnlyList<string> Columns(NounList list)
    {
        return _columns[(int)list];
    }

    /// <summary>What came of an act whose export answered
    /// <paramref name="status"/>, and its word.</summary>
    public (Acted Outcome, string Word) ActOutcome(XmipStatus status)
    {
        Check(RuntimeExports.ActOutcome(status, out Acted outcome, out XmipStr word));

        unsafe
        {
            return (outcome, word.Read());
        }
    }

    /// <summary>What <paramref name="code"/> means.</summary>
    public StatusMeaning Meaning(XmipStatus code)
    {
        Check(RuntimeExports.StatusMeaning(code, out XmipStatusMeaning said));

        unsafe
        {
            return new StatusMeaning(
                code, said.Known != 0, said.Name.Read(), said.Meaning.Read(),
                said.Retryable != 0, said.Terminal != 0);
        }
    }

    /// <summary>One line an operator can read for <paramref name="status"/>,
    /// by the library loaded last; the status's number where none is.</summary>
    internal static string Explain(XmipStatus status)
    {
        return Current?.Meaning(status).Meaning ?? $"status {status:D}";
    }

    /// <summary>The two boundaries this build speaks.</summary>
    public AbiBoundaries Boundaries()
    {
        Check(RuntimeExports.Boundaries(out XmipBoundaries said));

        unsafe
        {
            return new AbiBoundaries(
                said.ModuleVersion, said.ModuleEntrypoint.Read(),
                said.ModuleLibraryFileName.Read(), said.OperateVersion,
                said.OperateEntrypoint.Read());
        }
    }

    // An answer, asked again at its length where it did not fit.
    private static string Said<TState>(TState state, NativeAnswer.Asking<TState, byte> ask)
        where TState : allows ref struct
    {
        return NativeAnswer.Ask(
            state,
            Short,
            ask,
            static (_, status, said) =>
                Check(status) ? Encoding.UTF8.GetString(said) : string.Empty);
    }

    // The header's one shape (RuntimeDesign.TryCall). Each input is what the
    // runtime wrote, so a refusal is the runtime breaking its own promise.
    private static string Answered(RuntimeExports.TextAnswer export, string input, string argument)
    {
        return RuntimeDesign.TryCall(
                export, input, argument, out string? answer, out string? refusal)
            ? answer
            : throw new InvalidOperationException($"the runtime refused its own words: {refusal}");
    }

    private static string Word(Phrase which)
    {
        Check(RuntimeExports.Phrase(which, out XmipStr word));

        unsafe
        {
            return word.Read();
        }
    }

    private static string[] Listed(NounList list)
    {
        return NativeAnswer.Ask<NounList, XmipStr, string[]>(
            list,
            Columned,
            static (which, into, out count) =>
                RuntimeExports.ListColumns(which, into, (nuint)into.Length, out count),
            static (_, status, columns) =>
            {
                Check(status);

                unsafe
                {
                    return PublicationEntries.Words(columns);
                }
            });
    }

    private static long Nanos(DateTimeOffset at)
    {
        return (at - DateTimeOffset.UnixEpoch).Ticks * 100;
    }

    // Any other status is a runtime breaking section 28.3's promise, not an
    // answer. True, so a reader can say Check(status) ? read : none.
    private static bool Check(XmipStatus status) =>
        status == XmipStatus.Ok
            ? true
            : throw new InvalidOperationException(
                $"the runtime answered a word with status {status}");
}
