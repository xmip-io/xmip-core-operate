using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 9 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: a
/// program's audit record, recorded by the audit capability
/// (<c>xmip-core-audit</c>'s <c>ProgramAudit</c>) through the runtime's
/// library. The record, its policy, the file sink and the fallback to the
/// operating system's log are the capability's; this binds the one call once
/// for every .NET program (ADR-0062 clause 2). <see cref="TryRead"/> reads the
/// records back through the capability's one reader and query (ADR-0062,
/// amendment 2026-09-29).
/// </summary>
/// <remarks>
/// Pure in the header's sense: it reads no snapshot and holds nothing, so one
/// instance serves a whole process from any thread.
/// </remarks>
public sealed class RuntimeAudit
{
    // Where a record went and why fits in this. A longer sentence is cut
    // here rather than asked for again, because asking again would record
    // the act twice.
    private const int Said = 4096;

    // A page of records is this long or less, nearly always.
    private const int Page = 256 * 1024;

    internal RuntimeAudit()
    {
    }

    /// <summary>Section 9's symbol, which a runtime must export.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
        [OperateAbi.AuditEntrypoint, OperateAbi.AuditReadEntrypoint];

    /// <summary>
    /// Record one act of <paramref name="program"/>. <paramref name="directory"/>
    /// is where its records go when the program was told one; null or empty
    /// lets the capability decide.
    /// </summary>
    /// <exception cref="ArgumentException">A phase or severity the header does
    /// not define.</exception>
    public AuditOutcome Record(
        string program,
        string? directory,
        string action,
        AuditPhase phase,
        AuditSeverity severity,
        string? message,
        IReadOnlyDictionary<string, string>? properties)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(action);

        // The properties, key then value, as the header lays them out.
        string[] pairs = Pairs(properties ?? new Dictionary<string, string>());
        Span<byte> said = stackalloc byte[Said];

        XmipStatus status = RuntimeExports.Audit(
            program,
            directory ?? string.Empty,
            action,
            phase,
            severity,
            message ?? string.Empty,
            pairs,
            (nuint)pairs.Length,
            out AuditKept kept,
            said,
            (nuint)said.Length,
            out nuint length);

        if (status == XmipStatus.Invalid)
        {
            throw new ArgumentException(
                $"the runtime refused phase {phase} or severity {severity}");
        }

        string words = Encoding.UTF8.GetString(said[..(int)Math.Min(length, (nuint)said.Length)]);

        return status == XmipStatus.Ok
            ? new AuditRecordKept(kept, words)
            : new AuditRecordRefused(words);
    }

    /// <summary>
    /// The records in <paramref name="directory"/> — null or empty for the
    /// directory <c>XMIP_AUDIT_DIRECTORY</c> names — that
    /// <paramref name="query"/> asks for, key then value in the header's words
    /// (<c>pattern</c>, <c>location</c>, <c>host</c>, <c>program</c>,
    /// <c>record</c>, <c>severity</c>, <c>action</c>, <c>from</c>,
    /// <c>to</c>, <c>sort</c>, <c>order</c>, <c>offset</c>, <c>limit</c>):
    /// true with them in <paramref name="read"/>, or false with the
    /// capability's sentence in <paramref name="refusal"/> where it refused
    /// the query, as it refuses one a person typed that does not read.
    /// </summary>
    /// <exception cref="IOException">The file is there and could not be
    /// read, with why.</exception>
    public bool TryRead(
        string? directory,
        IReadOnlyList<KeyValuePair<string, string>> query,
        [NotNullWhen(true)] out AuditRead? read,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(query);

        (XmipStatus status, string said) = NativeAnswer.Ask(
            (Directory: directory ?? string.Empty, Query: Pairs(query)),
            Page,
            static (state, into, out length) => RuntimeExports.AuditRead(
                state.Directory,
                state.Query,
                (nuint)state.Query.Length,
                into,
                (nuint)into.Length,
                out length),
            static (_, status, answer) => (status, Encoding.UTF8.GetString(answer)));

        if (status == XmipStatus.Ok)
        {
            read = Answer(said);
            refusal = null;
            return true;
        }

        if (status == XmipStatus.Invalid)
        {
            read = null;
            refusal = said;
            return false;
        }

        // The file there and unreadable is storage failing; any other status
        // the runtime's defect.
        throw status == XmipStatus.Io
            ? new IOException(said)
            : new InvalidOperationException(
                $"the runtime answered an audit read with {status}");
    }

    // Each pair, key then value, as the header lays a list of pairs out.
    private static string[] Pairs(IEnumerable<KeyValuePair<string, string>> pairs)
    {
        return [.. pairs.SelectMany(pair => (string[])[pair.Key, pair.Value])];
    }

    internal static AuditRead Answer(string json)
    {
        using JsonDocument answer = JsonDocument.Parse(json);
        JsonElement root = answer.RootElement;

        return new AuditRead(
            root.GetProperty("file").GetString() ?? string.Empty,
            root.GetProperty("read").GetInt32(),
            root.GetProperty("matched").GetInt32(),
            root.GetProperty("offset").GetInt32(),
            root.GetProperty("limit").GetInt32(),
            [.. root.GetProperty("records").EnumerateArray().Select(Entry)],
            [.. root.GetProperty("groups").EnumerateArray().Select(Group)],
            Words(root, "actions"),
            [.. root.GetProperty("chains").EnumerateArray().Select(Chain)],
            [.. root.GetProperty("fragments").EnumerateArray().Select(Fragment)],
            Words(root, "columns"),
            Words(root, "severities"))
        {
            Categories = Categories(root),
        };
    }

    private static AuditEntry Entry(JsonElement record)
    {
        return new AuditEntry(
            Text(record, "audit_id") ?? string.Empty,
            Text(record, "at") ?? string.Empty,
            Text(record, "program") ?? string.Empty,
            Text(record, "host") ?? string.Empty,
            Text(record, "process") ?? string.Empty,
            Text(record, "location"),
            Text(record, "node"),
            Text(record, "cluster"),
            Text(record, "action") ?? string.Empty,
            Text(record, "phase") ?? string.Empty,
            Text(record, "severity") ?? string.Empty,
            Text(record, "message"),
            Text(record, "summary") ?? string.Empty,
            Texts(record.GetProperty("scope")),
            Texts(record.GetProperty("properties")))
        {
            Categories = Categories(record),
        };
    }

    private static AuditGroup Group(JsonElement group)
    {
        return new AuditGroup(
            Text(group, "kind") ?? string.Empty,
            Text(group, "who") ?? string.Empty,
            group.GetProperty("count").GetInt32(),
            group.GetProperty("warnings").GetInt32(),
            group.GetProperty("errors").GetInt32(),
            Text(group, "latest") ?? string.Empty);
    }

    private static AuditChain Chain(JsonElement chain)
    {
        return new AuditChain(
            Text(chain, "writer") ?? string.Empty,
            chain.GetProperty("records").GetInt64(),
            Flag(chain, "whole"),
            Text(chain, "said") ?? string.Empty);
    }

    private static AuditFragment Fragment(JsonElement fragment)
    {
        return new AuditFragment(
            fragment.GetProperty("offset").GetInt64(),
            fragment.GetProperty("length").GetInt64(),
            Flag(fragment, "sealed"),
            Text(fragment, "said") ?? string.Empty);
    }

    private static bool Flag(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out JsonElement value)
            && value.ValueKind == JsonValueKind.True;
    }

    // Older nodes may omit category information.
    private static string[] Categories(JsonElement element) =>
        element.TryGetProperty("categories", out _) ? Words(element, "categories") : [];

    private static string[] Words(JsonElement root, string name)
    {
        return [.. root.GetProperty(name).EnumerateArray().Select(
            word => word.GetString() ?? string.Empty)];
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;
    }

    private static Dictionary<string, string> Texts(JsonElement table)
    {
        return table.EnumerateObject().ToDictionary(
            pair => pair.Name, pair => pair.Value.GetString() ?? string.Empty,
            StringComparer.Ordinal);
    }
}
