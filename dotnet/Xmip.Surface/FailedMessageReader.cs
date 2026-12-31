using System.Globalization;
using System.Text.Json;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The one reader of the Messages that failed (runtime-model.md section 13):
/// where a scope's Send Port is, a list read without throwing, what a list
/// that is no answer says, and what a Send Port's evidence says of its
/// failed Messages. Acting on one is not here: a failed Message is a
/// Journey, and its Resume and Dismiss are that type's actions
/// (<see cref="IOperatorSurface.Act"/>).
/// </summary>
public static class FailedMessageReader
{
    /// <summary>
    /// The node and the Send Port a scope names: the node it is on
    /// (<see cref="ScopeTree.NodeScope"/>) and the name after its
    /// <c>SendPort</c> kind, decoded (ADR-0027, amendment 2026-12-09) —
    /// empty for each it does not name. The runtime's rule (section 28.2),
    /// the one a surface lists by.
    /// </summary>
    public static (string Node, string Port) PortAt(string scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        PortAnswer? at = JsonSerializer.Deserialize(
            RuntimeLibrary.Rules.Surfaces.PortAt(scope), SurfaceJson.Default.PortAnswer);

        return (at?.Node ?? string.Empty, at?.Port ?? string.Empty);
    }

    /// <summary>
    /// The Messages that failed at <paramref name="scope"/>, as
    /// <paramref name="read"/> lists them — or, where Xmip Storage did not
    /// answer it, <see cref="XmipFailedMessageList.Unanswered"/> in the runtime's
    /// words: said, not thrown, so a screen or a command shows it and goes on.
    /// </summary>
    public static XmipFailedMessageList Read(string scope, Func<XmipFailedMessageList> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        try
        {
            return read();
        }
        catch (InvalidOperationException unanswered)
        {
            return XmipFailedMessageList.Unanswered(
                $"the Messages that failed at {scope} could not be read: {unanswered.Message}");
        }
    }

    /// <summary>
    /// What a list of the Messages that failed at <paramref name="scope"/>
    /// says where it is no answer, read from <paramref name="source"/>: what
    /// the surface was told where it asked (<c>FAILED:</c>), or that it
    /// cannot list them, so nothing is known of the queue (<c>NOT
    /// LISTED:</c>). Empty where the list is an answer. The one sentence
    /// every surface says it with, the runtime's (section 28.2).
    /// </summary>
    public static string Unlisted(XmipFailedMessageList failed, string scope, string source)
    {
        ArgumentNullException.ThrowIfNull(failed);

        return RuntimeLibrary.Rules.Surfaces.Unlisted(JsonText.Document(writer =>
        {
            writer.WriteBoolean("listed", failed.Listed);
            writer.WriteString("failure", failed.Failure);
            writer.WriteString("scope", scope);
            writer.WriteString("source", source);
        }));
    }

    /// <summary>
    /// The last Message that failed at a Send Port, read from the evidence
    /// its node publishes at the Port's scope — the clause
    /// <c>; the Message of the Journey &lt;id&gt; failed: &lt;why&gt;</c> the runtime's
    /// <c>send_step::PortFigures::evidence</c> writes — or null where the
    /// evidence names none. The one reader of that clause; every surface
    /// that offers an action on the Message asks it.
    /// </summary>
    public static string? FailedIn(string? evidence)
    {
        const string Opening = "; the Message of the Journey ";
        const string Closing = " failed: ";

        int start = evidence?.IndexOf(Opening, StringComparison.Ordinal) ?? -1;

        if (evidence is null || start < 0)
        {
            return null;
        }

        start += Opening.Length;
        int end = evidence.IndexOf(Closing, start, StringComparison.Ordinal);

        return end > start && !evidence.AsSpan(start, end - start).ContainsAny(' ', ';')
            ? evidence[start..end]
            : null;
    }

    /// <summary>
    /// How many Messages that failed wait in a Send Port's queue now, read
    /// from the evidence its node publishes at the Port's scope — the figure
    /// <c>failed in its queue &lt;n&gt;</c> the runtime's
    /// <c>send_step::PortFigures::evidence</c> writes — or null where the
    /// evidence says none. Unlike <see cref="FailedIn"/>, which names the
    /// last Message that ever failed there, this is the queue as it stands:
    /// zero once every failed Message was resumed or dismissed.
    /// </summary>
    public static ulong? FailingIn(string? evidence)
    {
        const string Opening = "failed in its queue ";

        int start = evidence?.IndexOf(Opening, StringComparison.Ordinal) ?? -1;

        if (evidence is null || start < 0)
        {
            return null;
        }

        ReadOnlySpan<char> rest = evidence.AsSpan(start + Opening.Length);
        int digits = rest.IndexOfAnyExceptInRange('0', '9');

        return ulong.TryParse(
            digits < 0 ? rest : rest[..digits],
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out ulong failing)
            ? failing
            : null;
    }

    // Where a scope's Send Port is, as section 28.2 answers it.
    internal sealed record PortAnswer(string? Node, string? Port);
}
