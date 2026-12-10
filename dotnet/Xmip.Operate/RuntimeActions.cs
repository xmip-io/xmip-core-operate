using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 30 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: what the
/// type of an object does (ADR-0052, amendment 2026-12-09). An action belongs
/// to the type of an object; the type implements the trait that declares its
/// actions (<c>xmip-core-action</c>, the trait <c>Actionable</c>). Every type
/// and action is declared once, in Rust, as static data, and read here once
/// for the process; the preview a surface shows before an operator confirms
/// is the runtime's too. Nothing here keeps a word or a reason of its own.
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed class RuntimeActions
{
    // The descriptor fits in this; a longer answer is asked again at its
    // true length.
    private const int Described = 64 * 1024;

    private readonly Lazy<IReadOnlyList<ObjectType>> _declared;

    internal RuntimeActions()
    {
        _declared = new Lazy<IReadOnlyList<ObjectType>>(Read);
    }

    /// <summary>The symbols this binds, each of which a runtime exports, its
    /// remote build too.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.ActionTypesEntrypoint,
        OperateAbi.ActionPreviewEntrypoint,
    ];

    /// <summary>Every type Xmip declares and its actions, read once from
    /// <c>xmip_action_types_v1</c>.</summary>
    public IReadOnlyList<ObjectType> Types => _declared.Value;

    /// <summary>The type numbered <paramref name="number"/>; null for none.</summary>
    public ObjectType? Of(ushort number)
    {
        return Types.FirstOrDefault(type => type.Number == number);
    }

    /// <summary>The type an action's typed identifier names, and the action;
    /// null where Xmip declares no such action.</summary>
    public (ObjectType Type, ActionDeclared Action)? Declared(uint id)
    {
        ObjectType? type = Of(OperateAbi.ActionType(id));
        ActionDeclared? action = type?.Actions.FirstOrDefault(one => one.Id == id);

        return type is null || action is null ? null : (type, action);
    }

    /// <summary>The action of the type numbered <paramref name="type"/> a
    /// line or a person names <paramref name="word"/>, without regard to
    /// case: <c>replay</c>, <c>Resume</c>; null where the type declares
    /// none of that name.</summary>
    public ActionDeclared? Named(ushort type, string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        return Of(type)?.Actions.FirstOrDefault(action =>
            string.Equals(action.Word, word, StringComparison.OrdinalIgnoreCase)
            || string.Equals(action.Name, word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// What an operator sees before confirming <paramref name="action"/> on
    /// <paramref name="objects"/> (<c>xmip_action_preview_v1</c>): per object
    /// whether it applies and why not — the reason a surface greys it with —
    /// how many it applies to, and the one sentence a confirmation asks.
    /// Throws an <see cref="ArgumentException"/> with the runtime's refusal
    /// for no action Xmip declares.
    /// </summary>
    public ActionPreview Preview(uint action, IReadOnlyList<IActionable> objects)
    {
        ArgumentNullException.ThrowIfNull(objects);

        JsonArray asked = [];

        foreach (IActionable one in objects)
        {
            asked.Add((JsonNode)new JsonObject
            {
                ["node"] = one.Node,
                ["target"] = one.Target,
                ["state"] = one.State,
            });
        }

        string input = new JsonObject { ["action"] = action, ["objects"] = asked }.ToJsonString();
        (XmipStatus status, string answer) = NativeAnswer.Ask(
            input,
            Described,
            static (asked, into, out length) =>
                RuntimeExports.ActionPreview(asked, into, (nuint)into.Length, out length),
            static (_, status, said) => (status, Encoding.UTF8.GetString(said)));

        if (status != XmipStatus.Ok)
        {
            throw new ArgumentException(answer, nameof(action));
        }

        using JsonDocument read = JsonDocument.Parse(answer);
        JsonElement root = read.RootElement;
        (ObjectType Type, ActionDeclared Action)? declared = Declared(action);

        return new ActionPreview(
            action,
            declared?.Type.Name ?? Text(root, "type"),
            declared?.Action.Kind ?? ActionKind.NotYetAvailable,
            declared?.Action.Name ?? Text(root, "name"),
            Text(root, "asks"),
            root.TryGetProperty("acts", out JsonElement acts) ? acts.GetInt32() : 0,
            [.. root.GetProperty("objects").EnumerateArray().Select(one => new ObjectPreview(
                Text(one, "node"),
                Text(one, "target"),
                one.GetProperty("applies").GetBoolean(),
                Text(one, "said")))]);
    }

    // The descriptor, read once: static in the runtime, so never again.
    private static ObjectType[] Read()
    {
        return NativeAnswer.Ask(
            0,
            Described,
            static (_, into, out length) =>
                RuntimeExports.ActionTypes(into, (nuint)into.Length, out length),
            static (_, status, json) => status == XmipStatus.Ok
                ? Parsed(json)
                : throw new InvalidOperationException(
                    $"the runtime answered the types and their actions with {status}"));
    }

    private static ObjectType[] Parsed(ReadOnlySpan<byte> json)
    {
        Utf8JsonReader reader = new(json);
        using JsonDocument read = JsonDocument.ParseValue(ref reader);

        return [.. read.RootElement.GetProperty("types").EnumerateArray().Select(type =>
            new ObjectType(
                (ushort)type.GetProperty("number").GetInt32(),
                Text(type, "word"),
                Text(type, "name"),
                Text(type, "called"),
                Text(type, "key"),
                [.. type.GetProperty("actions").EnumerateArray().Select(Action)])
            {
                Audited = Text(type, "audited"),
            })];
    }

    private static ActionDeclared Action(JsonElement action)
    {
        return new ActionDeclared(
            action.GetProperty("id").GetUInt32(),
            (ActionKind)action.GetProperty("kind_number").GetInt32(),
            Text(action, "name"),
            Text(action, "word"),
            Text(action, "says"),
            Text(action, "who"),
            [.. action.GetProperty("when").EnumerateArray().Select(
                state => state.GetString() ?? string.Empty)],
            [.. action.GetProperty("otherwise").EnumerateArray().Select(pair =>
                new KeyValuePair<string, string>(
                    pair[0].GetString() ?? string.Empty, pair[1].GetString() ?? string.Empty))]);
    }

    private static string Text(JsonElement said, string name)
    {
        return said.TryGetProperty(name, out JsonElement value)
            ? value.GetString() ?? string.Empty
            : string.Empty;
    }
}
