using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 25 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: every
/// Report listed, each saying whether it presents data that already exists
/// or what a Quest probes first, and one opened (ADR-0072, amendment
/// 2026-11-10). The list, each entry's kind, every refusal and every answer
/// are <c>xmip-core-report</c>'s, forwarded by the runtime; this binds the one
/// call once for every .NET surface, so <c>xmip report</c>,
/// <c>Get-XmipReport</c> and the GUI's Reports view read the same answer.
/// </summary>
/// <remarks>
/// Pure in the header's sense: it holds nothing, so one instance serves a
/// whole process from any thread. The answer is the header's JSON, in memory
/// only (ADR-0031 clause 2). A node's build only, as section 23: a remote
/// build leaves it out, and <see cref="RuntimeRules.Reports"/> refuses in
/// words (<see cref="RemoteBuild"/>).
/// </remarks>
public sealed class RuntimeReports
{
    // What a list or an opened Report is in practice, so one call answers; a
    // longer one is asked for again at its true length.
    private const int Reported = 64 * 1024;

    private readonly int _room;

    internal RuntimeReports()
        : this(Reported)
    {
    }

    private RuntimeReports(int room)
    {
        _room = room;
    }

    /// <summary>Section 25's symbol, which a node's build exports.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } = [OperateAbi.ReportEntrypoint];

    /// <summary>The same call, its first ask made with
    /// <paramref name="room"/> bytes: how a test reaches the asking again at
    /// the true length.</summary>
    internal static RuntimeReports Starting(int room) => new(room);

    /// <summary>
    /// The act <paramref name="act"/> — <c>list</c> or <c>open</c> — on
    /// <paramref name="arguments"/>, a JSON object of the members the header
    /// names: true with the runtime's answer, JSON, in
    /// <paramref name="answer"/>; or false with the runtime's own sentence in
    /// <paramref name="refusal"/>, opening REFUSED for an act, a Report, a
    /// parameter or a row it does not take, or FAILED where a file could not
    /// be read or the probe's record was kept nowhere.
    /// </summary>
    /// <exception cref="InvalidOperationException">The runtime answered with
    /// a status section 25 does not name.</exception>
    public bool TryAsk(
        string act,
        string arguments,
        [NotNullWhen(true)] out string? answer,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(act);
        ArgumentNullException.ThrowIfNull(arguments);

        // A probe asked again probes again (section 5; section 25 audits
        // only the call that receives it).
        (XmipStatus status, string said) = NativeAnswer.Ask(
            (Act: act, Arguments: arguments),
            _room,
            static (state, into, out length) => RuntimeExports.Report(
                state.Act, state.Arguments, into, (nuint)into.Length, out length),
            static (_, status, said) => (status, Encoding.UTF8.GetString(said)));

        if (status == XmipStatus.Ok)
        {
            answer = said;
            refusal = null;
            return true;
        }

        if (status is XmipStatus.Invalid or XmipStatus.Io)
        {
            answer = null;
            refusal = said;
            return false;
        }

        throw new InvalidOperationException($"the runtime answered the Reports with {status}");
    }
}
