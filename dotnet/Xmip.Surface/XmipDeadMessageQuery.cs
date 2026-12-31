using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// What a surface asks of the Dead Message Queues it lists (ADR-0052,
/// amendment 2026-10-01), in the words every surface uses: the Dead Message
/// Queue view's address, <c>xmip dead-messages</c>'s arguments and
/// <c>Get-XmipDeadMessage</c>'s parameters are these names. Where the drill
/// stands — a cluster, a node, one Message — the scope pattern over each
/// entry's node and Message, and the order: written once, here, for every
/// surface.
/// </summary>
public sealed record XmipDeadMessageQuery
{
    /// <summary>The columns a list is ordered by, in the order a reader shows
    /// them. The first is the default: the oldest first. The runtime's
    /// (<c>xmip_list_columns_v1</c>).</summary>
    public static IReadOnlyList<string> Columns =>
        RuntimeLibrary.Rules.Sentences.Columns(NounList.DeadMessages);

    /// <summary>The scope pattern, <c>*</c> and <c>?</c>: an entry matches
    /// when its node, or its node and Message as one scope, does.</summary>
    public string? Pattern { get; init; }

    /// <summary>Where the drill stands: a cluster or a node, and every entry
    /// kept by a queue at or beneath it.</summary>
    public string? Location { get; init; }

    /// <summary>One Message, by its identifier, in the queue of the node at
    /// <see cref="Location"/>.</summary>
    public string? Message { get; init; }

    /// <summary>A column of <see cref="Columns"/>; null is the first.</summary>
    public string? Sort { get; init; }

    /// <summary>ascending or descending; null is ascending.</summary>
    public string? Order { get; init; }

    /// <summary>Whether the order is greatest first.</summary>
    public bool Descending => string.Equals(Order, "descending", StringComparison.Ordinal);

    /// <summary>The cluster an entry is in: its node's first segment.</summary>
    public static string Cluster(XmipDeadMessageRecord entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return ScopeTree.Parts(entry.Node) is [var cluster, ..] ? cluster : string.Empty;
    }

    /// <summary>The node's name, the segment after <c>node/</c> of
    /// <c>xmip:///&lt;cluster&gt;/node/&lt;node&gt;</c>.</summary>
    public static string NodeName(XmipDeadMessageRecord entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return ScopeTree.Node(entry.Node);
    }

    /// <summary>An entry as one scope: its node's, then its Message — what a
    /// pattern is matched against beside the node.</summary>
    public static string Scope(XmipDeadMessageRecord entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return ListQuery.Word(ListWord.DeadMessageScope, entry.Node, entry.Message);
    }

    /// <summary>
    /// What this query selects of <paramref name="entries"/>, in its order,
    /// with ties by node and place in the queue, in <paramref name="chosen"/>:
    /// the runtime's (<c>operate::surface::dead_message_query</c>). False,
    /// with its REFUSED sentence in <paramref name="refusal"/>, for a sort
    /// that is no column or an order that is neither word.
    /// </summary>
    public bool TryApply(
        IEnumerable<XmipDeadMessageRecord> entries,
        [NotNullWhen(true)] out IReadOnlyList<XmipDeadMessageRecord>? chosen,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(entries);

        return ListQuery.TryChosen(
            NounList.DeadMessages,
            entries,
            "dead_messages",
            Write,
            writer =>
            {
                ListQuery.Text(writer, "pattern", Pattern);
                ListQuery.Text(writer, "location", Location);
                ListQuery.Text(writer, "message", Message);
                ListQuery.Text(writer, "sort", Sort);
                ListQuery.Text(writer, "order", Order);
            },
            out chosen,
            out refusal);
    }

    // One entry in section 16's JSON: the members the query reads, each
    // decline an empty pair, since it orders by how many there are and reads
    // none of their words.
    private static void Write(Utf8JsonWriter writer, XmipDeadMessageRecord entry)
    {
        writer.WriteString("node", entry.Node);
        writer.WriteString("message", entry.Message);
        writer.WriteNumber("sequence", entry.Sequence);
        writer.WriteString("location", entry.ReceiveLocation);
        writer.WriteNumber("received_unix_nanos", ListQuery.Nanos(entry.Received));
        writer.WriteStartArray("declines");
        for (int decline = 0; decline < entry.Declines.Count; decline++)
        {
            writer.WriteStartArray();
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }
}
