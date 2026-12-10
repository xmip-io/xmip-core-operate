using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

// Section 24's calls through the node reached: a secret set, its value
// crossing inside the handle's connection and never said back, and the
// secrets a node keeps, never a value.
public sealed partial class RemoteNode
{
    // The secrets a node keeps, never a value, fit this first; a longer list
    // is asked again at its length.
    private const int Kept = 64 * 1024;

    /// <summary>
    /// Set the secret <paramref name="name"/> of <paramref name="kind"/> to
    /// the UTF-8 <paramref name="utf8"/>, which the caller holds and
    /// overwrites (<see cref="PinnedSecret"/>), through the node at
    /// <paramref name="node"/> — empty, the one node it runs — section 24:
    /// the value crosses inside the handle's connection and is never said
    /// back. The statuses are <see cref="Act"/>'s; the sentence in
    /// <paramref name="said"/>.
    /// </summary>
    public XmipStatus SetSecret(
        HeldCaller? caller, string node, string name, string kind, ReadOnlySpan<byte> utf8,
        out string said)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(kind);

        said = "disposed";

        if (!Enter())
        {
            return XmipStatus.Unavailable;
        }

        try
        {
            // Setting a secret is asked once: asking again would set it again.
            return NativeOnce.Ask(
                new Setting
                {
                    Remote = _handle,
                    Caller = caller?.Handle ?? 0,
                    Node = node,
                    Name = name,
                    Kind = kind,
                    Value = utf8,
                },
                RuntimeRemotes.Report,
                static (setting, into, out length) => RuntimeExports.Secret(
                    setting.Remote,
                    setting.Caller,
                    setting.Node,
                    setting.Name,
                    setting.Kind,
                    setting.Value,
                    into,
                    (nuint)into.Length,
                    out length),
                out said);
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>
    /// The secrets the node at <paramref name="node"/> keeps — empty, the
    /// one node it runs — as JSON in <paramref name="secrets"/>, never a value
    /// (section 24); false with why in <paramref name="refusal"/>.
    /// </summary>
    public bool TrySecrets(
        HeldCaller? caller,
        string node,
        [NotNullWhen(true)] out string? secrets,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(node);

        secrets = null;

        if (!Enter())
        {
            refusal = "disposed";
            return false;
        }

        try
        {
            (XmipStatus status, string text) = NativeAnswer.Ask(
                (Remote: _handle, Caller: caller?.Handle ?? 0, Node: node),
                Kept,
                static (listing, into, out length) => RuntimeExports.Secrets(
                    listing.Remote,
                    listing.Caller,
                    listing.Node,
                    into,
                    (nuint)into.Length,
                    out length),
                static (_, status, json) => (status, Encoding.UTF8.GetString(json)));

            if (status != XmipStatus.Ok)
            {
                refusal = text;
                return false;
            }

            secrets = text;
            refusal = null;
            return true;
        }
        finally
        {
            Exit();
        }
    }

    // What a secret is set with: its value the caller's bytes.
    private readonly ref struct Setting
    {
        internal RemoteHandle Remote { get; init; }
        internal ulong Caller { get; init; }
        internal string Node { get; init; }
        internal string Name { get; init; }
        internal string Kind { get; init; }
        internal ReadOnlySpan<byte> Value { get; init; }
    }
}
