using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 28.3 as a sentence is said: each asked of the runtime when it is
// said, in its words, a longer answer asked again at its length.
public sealed partial class RuntimeWords
{
    /// <summary>The sentence <paramref name="which"/> says of <paramref name="scope"/> on
    /// the surface <paramref name="source"/>.</summary>
    public string Sentence(Sentence which, string scope, string source)
    {
        return Said(
            (Which: which, Scope: scope, Source: source),
            static (state, into, out length) => RuntimeExports.Sentence(
                state.Which, state.Scope, state.Source, into, (nuint)into.Length, out length));
    }

    /// <summary>An act's <paramref name="outcome"/> and the node's
    /// <paramref name="result"/>, as a person reads them.</summary>
    public string ActSaid(Acted outcome, string result)
    {
        return Said(
            (Outcome: outcome, Result: result),
            static (state, into, out length) => RuntimeExports.ActSaid(
                state.Outcome, state.Result, into, (nuint)into.Length, out length));
    }

    /// <summary>How long before <paramref name="now"/> <paramref name="observed"/>
    /// was.</summary>
    public string Age(DateTimeOffset observed, DateTimeOffset now)
    {
        return Said(
            (From: Nanos(observed), To: Nanos(now)),
            static (state, into, out length) => RuntimeExports.Age(
                state.From, state.To, into, (nuint)into.Length, out length));
    }

    /// <summary>A figure with its thousands grouped, or a dash for none.</summary>
    public string Figure(ulong? value)
    {
        return Said(
            value,
            static (figure, into, out length) => RuntimeExports.Figure(
                figure.HasValue ? (byte)1 : (byte)0,
                figure ?? 0,
                into,
                (nuint)into.Length,
                out length));
    }

    /// <summary>The six figures, in their order, in one line.</summary>
    public string FiguresLine(IReadOnlyList<ulong?> six)
    {
        return Said(
            Figures(six, 6),
            static (figures, into, out length) => RuntimeExports.FiguresLine(
                figures.Has, figures.Values, into, (nuint)into.Length, out length));
    }

    /// <summary>The pressure on what a node bounds, the ten kinds
    /// <see cref="Counted.Threads"/> to <see cref="Counted.RoomBytes"/> in
    /// their order, in one line: each published figure as its word and its
    /// figure, nothing for one unpublished.</summary>
    public string PressureLine(IReadOnlyList<ulong?> ten)
    {
        return Said(
            Figures(ten, 10),
            static (figures, into, out length) => RuntimeExports.PressureLine(
                figures.Has, figures.Values, into, (nuint)into.Length, out length));
    }

    /// <summary><paramref name="value"/> as a surface shows it.</summary>
    public string Text(TextForm which, string value)
    {
        return Said(
            (Which: which, Value: value),
            static (state, into, out length) => RuntimeExports.Text(
                state.Which, state.Value, into, (nuint)into.Length, out length));
    }

    /// <summary>Who acts: <paramref name="stated"/> where it names someone,
    /// else <paramref name="user"/>.</summary>
    public string Who(string? stated, string user)
    {
        return Answered(RuntimeExports.Who, stated ?? string.Empty, user);
    }

    /// <summary>The sentence the verdict on <paramref name="path"/> says.</summary>
    public string Validated(string path, XmipStatus status, IReadOnlyList<string> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        return Said(
            (Path: path, Status: status, Problems: problems.ToArray()),
            static (state, into, out length) => RuntimeExports.Validated(
                state.Path,
                state.Status,
                state.Problems,
                (nuint)state.Problems.Length,
                into,
                (nuint)into.Length,
                out length));
    }

    /// <summary>The run <paramref name="run"/>, as <c>observe::Run</c>'s JSON,
    /// said.</summary>
    public string RunSaid(string run)
    {
        return Answered(RuntimeExports.RunSaid, run, string.Empty);
    }

    /// <summary>A node's declaration, as its JSON, said.</summary>
    public string CapabilitySaid(string declaration)
    {
        return Answered(RuntimeExports.CapabilitySaid, declaration, string.Empty);
    }

    /// <summary>A cluster, as its JSON — <c>name</c>, <c>short_name</c>,
    /// <c>file</c> — said: what a surface shows for it and the tooltip beside
    /// it (<c>operate::surface::cluster_named</c>).</summary>
    public string ClusterSaid(string cluster)
    {
        return Answered(RuntimeExports.ClusterSaid, cluster, string.Empty);
    }

    /// <summary>The places in <paramref name="entries"/> — the list
    /// <paramref name="list"/> as its section's JSON — that
    /// <paramref name="query"/> chooses, in its order, in
    /// <paramref name="places"/>; or false with the runtime's sentence in
    /// <paramref name="refused"/>, a query a person wrote wrong.</summary>
    public bool TryListQuery(
        NounList list,
        string entries,
        string query,
        [NotNullWhen(true)] out JsonDocument? places,
        [NotNullWhen(false)] out string? refused)
    {
        (JsonDocument? read, string? said) = NativeAnswer.Ask<
            (NounList List, string Entries, string Query), (JsonDocument?, string?)>(
            (list, entries, query),
            Short,
            static (state, into, out length) => RuntimeExports.ListQuery(
                state.List, state.Entries, state.Query, into, (nuint)into.Length, out length),
            static (_, status, said) =>
            {
                if (status != XmipStatus.Ok)
                {
                    return (null, Encoding.UTF8.GetString(said));
                }

                // Parsed from the answer's UTF-8 as it stands, never a string.
                Utf8JsonReader reader = new(said);
                return (JsonDocument.ParseValue(ref reader), null);
            });

        if (read is not null)
        {
            places = read;
            refused = null;
            return true;
        }

        places = null;
        refused = said ?? string.Empty;
        return false;
    }

    /// <summary>The word <paramref name="which"/> a row shows, from its two
    /// texts.</summary>
    public string ListWord(ListWord which, string first, string second)
    {
        return Said(
            (Which: which, First: first, Second: second),
            static (state, into, out length) => RuntimeExports.ListWords(
                state.Which, state.First, state.Second, into, (nuint)into.Length, out length));
    }

    // `count` figures, whether each is published and its value, as a line
    // asks for them.
    private static (byte[] Has, ulong[] Values) Figures(IReadOnlyList<ulong?> figures, int count)
    {
        ArgumentNullException.ThrowIfNull(figures);

        byte[] has = new byte[count];
        ulong[] values = new ulong[count];

        for (int at = 0; at < count; at++)
        {
            has[at] = figures[at].HasValue ? (byte)1 : (byte)0;
            values[at] = figures[at] ?? 0;
        }

        return (has, values);
    }
}
