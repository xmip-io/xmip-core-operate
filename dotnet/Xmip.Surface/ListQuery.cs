using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// A node's nouns listed, chosen and ordered as a query asks, by the one
/// rule every surface lists them by: <c>operate::surface</c>'s queries over
/// <c>list_order</c> — a text compared ordinally — asked through
/// <c>xmip_list_query_v1</c> (ADR-0052, amendment 2026-11-18). The list
/// crosses as its section's JSON and comes back as places in it, so every
/// record a surface read is the one it shows.
/// </summary>
internal static class ListQuery
{
    // What a list that does not change was asked, by the question, kept as
    // long as the list: a publication's list is read once and asked again by
    // every render over it, so each question crosses once a publication. A
    // list's answer has one form, so the list and the question key it.
    private static readonly ConditionalWeakTable<object, ConcurrentDictionary<string, object>>
        s_answered = [];

    /// <summary>
    /// The entries of <paramref name="entries"/> that <paramref name="query"/>
    /// chooses, in its order, in <paramref name="chosen"/>: the list
    /// <paramref name="list"/> written under <paramref name="key"/> by
    /// <paramref name="write"/>, each entry an object with the members the
    /// query reads. False, with the runtime's REFUSED sentence in
    /// <paramref name="refusal"/>, for a sort that is no column or an order
    /// that is neither word: a query a person wrote wrong. A list that cannot
    /// change — a publication's — is asked each question once.
    /// </summary>
    public static bool TryChosen<T>(
        NounList list,
        IEnumerable<T> entries,
        string key,
        Action<Utf8JsonWriter, T> write,
        Action<Utf8JsonWriter> query,
        [NotNullWhen(true)] out IReadOnlyList<T>? chosen,
        [NotNullWhen(false)] out string? refusal)
    {
        T[] given = [.. entries];

        if (!TryAnswer<T, int[]>(
            list,
            (entries, given),
            (key, write),
            query,
            static answer => [.. Places(answer, "places")],
            out int[]? places,
            out refusal))
        {
            chosen = null;
            return false;
        }

        chosen = [.. places.Select(at => given[at])];
        return true;
    }

    /// <summary>
    /// The runtime's answer to <paramref name="query"/> over the list
    /// <paramref name="list"/>, read by <paramref name="read"/> into
    /// <paramref name="answer"/>: the entries as given, and as one array to
    /// write; each written under its key by its writer. False, with what the
    /// runtime refused of the query in <paramref name="refusal"/>. A list
    /// that cannot change — a publication's — is asked each question once; a
    /// refusal is not kept.
    /// </summary>
    public static bool TryAnswer<T, TRead>(
        NounList list,
        (IEnumerable<T> Entries, T[] Given) listed,
        (string Key, Action<Utf8JsonWriter, T> Write) written,
        Action<Utf8JsonWriter> query,
        Func<JsonElement, TRead> read,
        [NotNullWhen(true)] out TRead? answer,
        [NotNullWhen(false)] out string? refusal)
        where TRead : class
    {
        string asked = JsonText.Document(query);
        string question = $"{list:D}{asked}";
        ConcurrentDictionary<string, object>? kept =
            listed.Entries is IReadOnlyList<T> and not ICollection<T> { IsReadOnly: false }
                ? s_answered.GetOrCreateValue(listed.Entries)
                : null;

        if (kept is not null && kept.TryGetValue(question, out object? known))
        {
            answer = (TRead)known;
            refusal = null;
            return true;
        }

#pragma warning disable CA2000 // A refusal leaves no document; an answer's is disposed below
        if (!TryAsked(
            list,
            Listed(listed.Given, written.Key, written.Write),
            asked,
            out JsonDocument? places,
            out refusal))
#pragma warning restore CA2000
        {
            answer = null;
            return false;
        }

        // The answer read whole before its document is let go.
        using (places)
        {
            answer = read(places.RootElement);
        }

        if (kept is not null)
        {
            answer = (TRead)kept.GetOrAdd(question, answer);
        }

        return true;
    }

    /// <summary>The list written as its section's JSON: <c>{"key": [...]}</c>.</summary>
    public static string Listed<T>(
        IReadOnlyList<T> entries, string key, Action<Utf8JsonWriter, T> write,
        Action<Utf8JsonWriter>? extra = null)
    {
        return JsonText.Document(writer =>
        {
            writer.WriteStartArray(key);
            foreach (T entry in entries)
            {
                writer.WriteStartObject();
                write(writer, entry);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            extra?.Invoke(writer);
        });
    }

    /// <summary>The runtime's answer to <paramref name="query"/>, its JSON,
    /// over <paramref name="listed"/>, which the caller disposes; false, with
    /// the runtime's sentence in <paramref name="refusal"/>, for a query a
    /// person wrote wrong.</summary>
    public static bool TryAsked(
        NounList list,
        string listed,
        string query,
        [NotNullWhen(true)] out JsonDocument? places,
        [NotNullWhen(false)] out string? refusal)
    {
        return RuntimeLibrary.Rules.Sentences.TryListQuery(
            list, listed, query, out places, out refusal);
    }

    /// <summary>The places an answer lists under <paramref name="name"/>.</summary>
    public static IEnumerable<int> Places(JsonElement answer, string name)
    {
        return answer.GetProperty(name).EnumerateArray().Select(at => at.GetInt32());
    }

    /// <summary>A moment as the section's JSON writes one: Unix nanoseconds.</summary>
    public static long Nanos(DateTimeOffset at)
    {
        return (at - DateTimeOffset.UnixEpoch).Ticks * 100;
    }

    /// <summary>A text member, where it is given.</summary>
    public static void Text(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is not null)
        {
            writer.WriteString(name, value);
        }
    }

    /// <summary>The words a row shows (<c>xmip_list_words_v1</c>).</summary>
    public static string Word(ListWord which, string first, string second)
    {
        return RuntimeLibrary.Rules.Sentences.ListWord(which, first, second);
    }
}
