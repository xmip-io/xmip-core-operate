using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

// How each call of sections 19, 22 and 23 is asked, and what a refusal says.
public sealed partial class RuntimeCertificates
{
    // An answer of these sections fits this first: two or three paths, a
    // chain, a sentence, what a request signs, or an authority's register.
    private const int Answered = 16 * 1024;

    // A call that writes files: asked once, as asking again would find its
    // own files there.
    private static XmipStatus Written<TState>(
        TState state, NativeAnswer.Asking<TState, byte> ask, out string text)
        where TState : allows ref struct
    {
        return NativeOnce.Ask(state, Answered, ask, out text);
    }

    // A call that writes nothing: asked again at the true length where the
    // answer did not fit.
    private static (XmipStatus Status, string Text) Read<TState>(
        TState state, NativeAnswer.Asking<TState, byte> ask)
        where TState : allows ref struct
    {
        return NativeAnswer.Ask(
            state,
            Answered,
            ask,
            static (_, status, said) => (status, Encoding.UTF8.GetString(said)));
    }

    // As Read, the answer the bytes the runtime wrote.
    private static (XmipStatus Status, byte[] Bytes) Bytes<TState>(
        TState state, NativeAnswer.Asking<TState, byte> ask)
        where TState : allows ref struct
    {
        return NativeAnswer.Ask(
            state, Answered, ask, static (_, status, said) => (status, said.ToArray()));
    }

    private static string Refusal(XmipStatus status, string text)
    {
        return status == XmipStatus.Invalid ? text : $"the runtime answered with {status}";
    }

    // The answer where the call answered OK, else what it refused with.
    private static bool Answer(
        XmipStatus status,
        string text,
        [NotNullWhen(true)] out string? answer,
        [NotNullWhen(false)] out string? refusal)
    {
        if (status == XmipStatus.Ok)
        {
            answer = text;
            refusal = null;
            return true;
        }

        answer = null;
        refusal = Refusal(status, text);
        return false;
    }

    // Whether a remote build lacks the call, which it refuses in words then.
    private bool Lacks(
        bool carried, IReadOnlyList<string> entrypoints, [NotNullWhen(true)] out string? refusal)
    {
        refusal = carried ? null : RemoteBuild.Refusal(_library, entrypoints);
        return refusal is not null;
    }
}
