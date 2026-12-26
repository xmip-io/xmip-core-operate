using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// An act at a node's door comes to one of four outcomes (ADR-0014,
/// amendment 2026-11-13): taken, asked — written to Xmip Storage and not
/// taken yet, the status <c>XMIP_E_AGAIN</c>, which is no failure —
/// refused, or uncertain, sent and never answered; every act's record carries
/// it, and every command says it first in words.
/// </summary>
public sealed class ActOutcomeTest
{
    [Fact]
    public void AStatusOfTheActIsItsOutcome()
    {
        Assert.Equal(Acted.Taken, ActOutcomes.Of(XmipStatus.Ok));
        Assert.Equal(Acted.Asked, ActOutcomes.Of(XmipStatus.Again));
        foreach (XmipStatus refused in new[]
                 {
                     XmipStatus.Auth, XmipStatus.NotFound, XmipStatus.Invalid,
                     XmipStatus.Io, XmipStatus.Unavailable,
                 })
        {
            Assert.Equal(Acted.Refused, ActOutcomes.Of(refused));
        }

        Assert.Equal(Acted.Uncertain, ActOutcomes.Of(XmipStatus.Truncated));
        Assert.Equal(Acted.Uncertain, ActOutcomes.Of(XmipStatus.Panic));
        Assert.Equal("asked", Acted.Asked.Word());
        Assert.Equal("uncertain", Acted.Uncertain.Word());
    }

    [Fact]
    public void AnObjectActedIsAppliedOnlyWhereTaken()
    {
        string node = TestCluster.Read().NodeScope(0);
        ObjectActed paused =
            new(node, "Orders", "Subscription", "Pause", Acted.Taken, "paused");
        Assert.True(paused.Applied);
        Assert.False(
            new ObjectActed(node, "j-1", "Journey", "Resume", Acted.Refused, "REFUSED: gone")
                .Applied);
        ObjectActed asked = new(node, "m-1", "Message", "Replay", Acted.Asked, "asked of it");
        Assert.False(asked.Applied, "asked is not taken");
        Assert.Equal(Acted.Asked, asked.Outcome);
    }

    [Fact]
    public void ACommandSaysTheOutcomeFirstInWords()
    {
        Assert.Equal("OK. paused", ActOutcomes.Said(Acted.Taken, "paused"));
        Assert.Equal(
            "ASKED. asked of receiving; not taken yet",
            ActOutcomes.Said(Acted.Asked, "asked of receiving; not taken yet"));
        Assert.Equal("REFUSED: gone", ActOutcomes.Said(Acted.Refused, "gone"));
        Assert.Equal(
            "UNCERTAIN: the line dropped",
            ActOutcomes.Said(Acted.Uncertain, "the line dropped"));
    }
}
