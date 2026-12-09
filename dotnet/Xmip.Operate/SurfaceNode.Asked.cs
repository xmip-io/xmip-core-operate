using System.Text.Json;
using System.Text.Json.Nodes;

namespace Xmip.Operate;

// What a surface asks of a node as a caller — an action on objects of its
// type, a scope's pause or resume, the failed Messages, the secrets kept and
// one set — each answered in the runtime's JSON or refused in its words.
public sealed partial class SurfaceNode
{
    /// <summary>The action <paramref name="action"/>, by its typed
    /// identifier (section 30), on <paramref name="objects"/>, each at its
    /// node and carrying the state it was found in, as
    /// <paramref name="caller"/>: each node is asked once with every object
    /// of its own (<c>xmip_surface_act_v1</c>), and what came of each,
    /// XMIP_ACTED_*, and the node's sentence are answered in the objects'
    /// order.</summary>
    public IReadOnlyList<(string Node, string Target, int Outcome, string Said)> Act(
        HeldCaller? caller, uint action, IReadOnlyList<IActionable> objects)
    {
        ArgumentNullException.ThrowIfNull(objects);

        JsonArray asked = [];

        foreach (IActionable one in objects)
        {
            asked.Add((JsonNode)new JsonObject
            {
                ["node"] = one.Node,
                ["target"] = one.Target,
                ["expected"] = one.State,
            });
        }

        string input = new JsonObject
        {
            ["action"] = action,
            ["objects"] = asked,
        }.ToJsonString();
        JsonElement said = Asked(() => Taken(
            calls.Act(handle, caller?.Handle ?? 0, input, out string text), text));
        return [.. said.GetProperty("results").EnumerateArray().Select(one => (
            Text(one, "node"), Text(one, "target"), one.GetProperty("outcome").GetInt32(),
            Text(one, "said")))];
    }

    /// <summary>Pause or resume <paramref name="scope"/>, the action
    /// <c>pause</c> or <c>resume</c>, asked as <paramref name="caller"/> at
    /// the door of the node the scope is on (ADR-0014, amendment
    /// 2026-12-09): whether it was taken, the outcome and the sentence.
    /// <paramref name="who"/> is said only where no node is asked.</summary>
    public (bool Applied, int Outcome, string Result) Control(
        HeldCaller? caller, string scope, string action, string who)
    {
        string asked = new JsonObject
        {
            ["scope"] = scope,
            ["action"] = action,
            ["who"] = who,
        }.ToJsonString();
        JsonElement said = Asked(() => Taken(
            calls.Control(handle, caller?.Handle ?? 0, asked, out string text), text));
        return (
            said.GetProperty("applied").GetBoolean(),
            said.GetProperty("outcome").GetInt32(),
            Text(said, "result"));
    }

    /// <summary>The Messages that failed at or beneath <paramref name="scope"/>,
    /// each Port's page from <paramref name="from"/>, at most
    /// <paramref name="most"/>: section 16's JSON with <c>listed</c> and
    /// <c>failure</c>.</summary>
    public string Failed(string scope, ulong from, uint most)
    {
        string asked = new JsonObject
        {
            ["scope"] = scope,
            ["from"] = from,
            ["most"] = most,
        }.ToJsonString();
        return Within(() => Taken(calls.Failed(handle, asked, out string text), text));
    }

    /// <summary>The secrets the node at <paramref name="node"/> keeps, as
    /// <paramref name="caller"/>: true with their JSON, false with why not.</summary>
    public bool Secrets(HeldCaller? caller, string node, out string said)
    {
        string text = string.Empty;
        int status = 0;
        _ = Within(() =>
        {
            status = calls.Secrets(handle, caller?.Handle ?? 0, node, out text);
            return text;
        });
        said = text;
        return status == 0;
    }

    /// <summary>Set the secret <paramref name="name"/> of <paramref name="kind"/>
    /// to <paramref name="value"/> through the node at <paramref name="node"/>,
    /// as <paramref name="caller"/>: whether it was set, and the sentence.</summary>
    public (bool Applied, string Result) SetSecret(
        HeldCaller? caller, string node, string name, string kind, string value)
    {
        string asked = new JsonObject
        {
            ["node"] = node,
            ["name"] = name,
            ["kind"] = kind,
        }.ToJsonString();
        JsonElement said = Asked(() => Taken(
            calls.SetSecret(handle, caller?.Handle ?? 0, asked, value, out string text), text));
        return (said.GetProperty("applied").GetBoolean(), Text(said, "result"));
    }

    // The runtime's answer where it took the asking, refused in its words
    // where it did not.
    private static string Taken(int status, string text)
    {
        return status == 0 ? text : throw Refused(text);
    }
}
