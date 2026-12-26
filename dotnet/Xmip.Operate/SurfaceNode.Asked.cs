using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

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
    /// order, true. False with the surface's words in
    /// <paramref name="refusal"/> where it refused the call whole: no action
    /// Xmip declares, or input that does not read.</summary>
    public bool TryAct(
        HeldCaller? caller,
        uint action,
        IReadOnlyList<IActionable> objects,
        [NotNullWhen(true)] out IReadOnlyList<(
            string Node, string Target, int Outcome, string Said)>? acted,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(objects);

        SurfaceObjectWire[] asked = new SurfaceObjectWire[objects.Count];

        for (int at = 0; at < asked.Length; at++)
        {
            IActionable one = objects[at];
            asked[at] = new SurfaceObjectWire(one.Node, one.Target, one.State);
        }

        string input = JsonSerializer.Serialize(
            new SurfaceActAskedWire(action, asked), OperateJson.Default.SurfaceActAskedWire);
        if (!TryTaken(
            RuntimeExports.SurfaceAct,
            caller?.Handle ?? 0,
            input,
            again: false,
            OperateJson.Default.SurfaceActedWire,
            out SurfaceActedWire? said,
            out string? why,
            out XmipStatus status,
            NativeOnce.ActRoom(Answered, asked.Length, Encoding.UTF8.GetByteCount(input))))
        {
            // Asked, and the answer lost: each may have been done, which is
            // no refusal.
            bool uncertain = status == XmipStatus.Truncated;
            acted = uncertain
                ? [.. asked.Select(one => (one.Node, one.Target, (int)Acted.Uncertain, why))]
                : null;
            refusal = uncertain ? null : why;
            return uncertain;
        }

        (string, string, int, string)[] results = new (string, string, int, string)[
            said.Results.Count];

        for (int at = 0; at < results.Length; at++)
        {
            SurfaceResultWire one = said.Results[at];
            results[at] = (
                OperateJson.Text(one.Node),
                OperateJson.Text(one.Target),
                one.Outcome,
                OperateJson.Text(one.Said));
        }

        acted = results;
        refusal = null;
        return true;
    }

    /// <summary>Pause or resume <paramref name="scope"/>, the action
    /// <c>pause</c> or <c>resume</c>, asked as <paramref name="caller"/> at
    /// the door of the node the scope is on (ADR-0014, amendment
    /// 2026-12-09): whether it was taken, the outcome and the sentence.
    /// <paramref name="who"/> is said only where no node is asked.</summary>
    public (bool Applied, int Outcome, string Result) Control(
        HeldCaller? caller, string scope, string action, string who)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(who);

        string asked = JsonSerializer.Serialize(
            new ControlAskedWire(scope, action, who), OperateJson.Default.ControlAskedWire);

        return TryTaken(
            RuntimeExports.SurfaceControl,
            caller?.Handle ?? 0,
            asked,
            again: false,
            OperateJson.Default.ControlledWire,
            out ControlledWire? said,
            out string? refusal,
            out XmipStatus status)
                ? (said.Applied, said.Outcome, OperateJson.Text(said.Result))
                : status == XmipStatus.Truncated
                    ? (false, (int)Acted.Uncertain, UncertainSaid(refusal))
                    : throw new InvalidOperationException(refusal);
    }

    /// <summary>The Messages that failed at or beneath <paramref name="scope"/>,
    /// each Port's page from <paramref name="from"/>, at most
    /// <paramref name="most"/>: section 16's JSON with <c>listed</c> and
    /// <c>failure</c>.</summary>
    public string Failed(string scope, ulong from, uint most)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ObjectDisposedException.ThrowIf(!Enter(), this);

        try
        {
            string asked = JsonSerializer.Serialize(
                new FailedAskedWire(scope, from, most), OperateJson.Default.FailedAskedWire);
            (XmipStatus status, string text) = Text(RuntimeExports.SurfaceFailed, 0, asked);

            return status == XmipStatus.Ok ? text : throw new InvalidOperationException(text);
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>The secrets the node at <paramref name="node"/> keeps, as
    /// <paramref name="caller"/>: true with their JSON in
    /// <paramref name="secrets"/>, false with why not.</summary>
    public bool TrySecrets(
        HeldCaller? caller,
        string node,
        [NotNullWhen(true)] out string? secrets,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(node);
        ObjectDisposedException.ThrowIf(!Enter(), this);

        try
        {
            (XmipStatus status, string said) = Text(
                RuntimeExports.SurfaceSecrets, caller?.Handle ?? 0, node);

            if (status != XmipStatus.Ok)
            {
                secrets = null;
                refusal = said;
                return false;
            }

            secrets = said;
            refusal = null;
            return true;
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>Set the secret <paramref name="name"/> of <paramref name="kind"/>
    /// to the UTF-8 <paramref name="utf8"/>, which the caller holds and
    /// overwrites (<see cref="PinnedSecret"/>), through the node at
    /// <paramref name="node"/>, as <paramref name="caller"/>: whether it was
    /// set, the outcome, XMIP_ACTED_*, and the sentence.</summary>
    public (bool Applied, int Outcome, string Result) SetSecret(
        HeldCaller? caller, string node, string name, string kind, ReadOnlySpan<byte> utf8)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(kind);
        ObjectDisposedException.ThrowIf(!Enter(), this);

        try
        {
            string asked = JsonSerializer.Serialize(
                new SecretAskedWire(node, name, kind), OperateJson.Default.SecretAskedWire);

            // Setting a secret is asked once: asking again would set it again.
            SecretSetWire said = NativeOnce.Ask<Setting, SecretSetWire>(
                new Setting
                {
                    Surface = _handle,
                    Caller = caller?.Handle ?? 0,
                    Asked = asked,
                    Value = utf8,
                },
                Answered,
                static (setting, into, out length) => RuntimeExports.SurfaceSetSecret(
                    setting.Surface,
                    setting.Caller,
                    setting.Asked,
                    setting.Value,
                    into,
                    (nuint)into.Length,
                    out length),
                static (_, status, json) => SecretSet(status, json));

            return (said.Applied, said.Outcome, OperateJson.Text(said.Result));
        }
        finally
        {
            Exit();
        }
    }

    // What setting a secret came to: said by the node, or lost on its way.
    private static SecretSetWire SecretSet(XmipStatus status, ReadOnlySpan<byte> json) =>
        status == XmipStatus.Ok
            ? OperateJson.Read(json, OperateJson.Default.SecretSetWire)
            : status == XmipStatus.Truncated
                ? new SecretSetWire(
                    false, (int)Acted.Uncertain, UncertainSaid(NativeOnce.Uncertain))
                : throw Refused(json);

    // What the runtime says of an act whose answer was lost, its word first.
    private static string UncertainSaid(string why) =>
        RuntimeWords.Current?.ActSaid(Acted.Uncertain, why) ?? why;

    // What a secret is set with: its value the caller's bytes.
    private readonly ref struct Setting
    {
        internal SurfaceHandle Surface { get; init; }
        internal ulong Caller { get; init; }
        internal string Asked { get; init; }
        internal ReadOnlySpan<byte> Value { get; init; }
    }
}
