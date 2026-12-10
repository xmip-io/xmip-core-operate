using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>
/// What came of an operator's act at a node's door (ADR-0014, amendment
/// 2026-11-13), the header's <c>XMIP_ACTED_*</c> as <see cref="Acted"/> says
/// it: taken by the node it is asked of; asked — written to Xmip Storage and
/// not taken yet within the door's bound, its node taking it as soon as it
/// runs; or refused, by role, by the door or by the node. Every act's record
/// carries it, so the command line, the PowerShell module and the GUIs say
/// the same word. What a status comes to, its word and its sentence are the
/// runtime's (<c>operate::surface::acted</c>, section 28.3).
/// </summary>
public static class ActOutcomes
{
    /// <summary>
    /// <see cref="Acted.Taken"/> for <c>XMIP_OK</c>,
    /// <see cref="Acted.Asked"/> for <c>XMIP_E_AGAIN</c> — asked, not a
    /// failure — and <see cref="Acted.Refused"/> for any other.
    /// </summary>
    public static Acted Of(XmipStatus status)
    {
        return RuntimeLibrary.Rules.Sentences.ActOutcome(status).Outcome;
    }

    /// <summary>The word a surface says it by: <c>taken</c>, <c>asked</c>,
    /// <c>refused</c> — <c>ActOutcome::word</c>, the runtime's.</summary>
    public static string Word(this Acted outcome)
    {
        return RuntimeLibrary.Rules.Sentences.OutcomeWord(outcome);
    }

    /// <summary>
    /// What a command says of an act that came to <paramref name="outcome"/>,
    /// saying <paramref name="result"/>, its outcome first in words:
    /// <c>OK.</c>, <c>ASKED.</c> or <c>REFUSED:</c> — <c>ActOutcome::said</c>,
    /// the runtime's.
    /// </summary>
    public static string Said(Acted outcome, string result)
    {
        return RuntimeLibrary.Rules.Sentences.ActSaid(outcome, result);
    }
}
