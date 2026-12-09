using System.Text.Json;
using System.Text.Json.Nodes;

namespace Xmip.Operate;

// What a surface asks of a node (section 28.2): an act on a noun, on a
// failed Message, a scope paused or resumed, the failed Messages listed, and
// the secrets a node keeps, read or set; each refused in the runtime's words.
public sealed partial class SurfaceNode
{
    /// <summary>An act on the <paramref name="noun"/> called
    /// <paramref name="target"/> of the node at <paramref name="node"/>, in
    /// the runtime's words, as <paramref name="caller"/>: what came of it,
    /// XMIP_ACTED_*, and the node's sentence.</summary>
    public (int Outcome, string Said) Act(
        HeldCaller? caller, string node, string noun, string target, string act)
    {
        string asked = new JsonObject
        {
            ["node"] = node,
            ["noun"] = noun,
            ["target"] = target,
            ["act"] = act,
        }.ToJsonString();
        JsonElement said = Asked(() => calls.Act(
            handle, caller?.Handle ?? 0, asked, out string text) == 0 ? text : throw Refused(text));
        return (said.GetProperty("outcome").GetInt32(), Text(said, "said"));
    }

    /// <summary>An act on the failed Message of <paramref name="journey"/> at
    /// <paramref name="scope"/>, asked of the node the scope is on, as
    /// <paramref name="caller"/>: the node, the outcome and the sentence.</summary>
    public (string Node, int Outcome, string Said) ActMessage(
        HeldCaller? caller, string scope, string journey, string act)
    {
        string asked = new JsonObject
        {
            ["scope"] = scope,
            ["journey"] = journey,
            ["act"] = act,
        }.ToJsonString();
        JsonElement said = Asked(() => calls.ActMessage(
            handle, caller?.Handle ?? 0, asked, out string text) == 0 ? text : throw Refused(text));
        return (Text(said, "node"), said.GetProperty("outcome").GetInt32(), Text(said, "said"));
    }

    /// <summary>Pause or resume <paramref name="scope"/>, the action
    /// <c>pause</c> or <c>resume</c>, as <paramref name="who"/>.</summary>
    public (bool Applied, string Result) Control(string scope, string action, string who)
    {
        string asked = new JsonObject
        {
            ["scope"] = scope,
            ["action"] = action,
            ["who"] = who,
        }.ToJsonString();
        JsonElement said = Asked(() => calls.Control(handle, asked, out string text) == 0
            ? text
            : throw Refused(text));
        return (said.GetProperty("applied").GetBoolean(), Text(said, "result"));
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
        return Within(() => calls.Failed(handle, asked, out string text) == 0
            ? text
            : throw Refused(text));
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
        JsonElement said = Asked(() => calls.SetSecret(
            handle, caller?.Handle ?? 0, asked, value, out string text) == 0
            ? text
            : throw Refused(text));
        return (said.GetProperty("applied").GetBoolean(), Text(said, "result"));
    }
}
