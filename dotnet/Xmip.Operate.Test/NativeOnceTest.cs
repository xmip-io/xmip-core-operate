using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

public sealed class NativeOnceTest
{
    [Fact]
    public void LargeActsHaveRoomForEachResultAndNeverRepeatAnAction()
    {
        string uncertain =
            RuntimeRulesTest.Rules.Sentences.Phrase(Phrase.UncertainAct);
        int calls = 0;
        int room = NativeOnce.ActRoom(65536, 500, 30000);
        XmipStatus status = NativeOnce.Ask(0, room, Ask, out string said);

        Assert.Equal(1, calls);
        Assert.Equal(XmipStatus.Truncated, status);
        Assert.Equal(uncertain, said);
        Assert.Contains("before repeating it", said, StringComparison.Ordinal);

        XmipStatus Ask(int state, Span<byte> answer, out nuint needed)
        {
            calls++;
            Assert.True(answer.Length >= 530000);
            needed = (nuint)answer.Length + 1;
            return XmipStatus.Ok;
        }
    }

    // A panic says nothing of how far the act came (open problem 709), so
    // it is never read as a refusal, nor asked again.
    [Fact]
    public void AnActThatPanickedMayHaveBeenDoneAndIsNotRepeated()
    {
        int calls = 0;
        XmipStatus status = NativeOnce.Ask(0, 1024, Ask, out string said);

        Assert.Equal(1, calls);
        Assert.Equal(XmipStatus.Truncated, status);
        Assert.Equal(
            RuntimeRulesTest.Rules.Sentences.Phrase(Phrase.UncertainAct), said);

        XmipStatus Ask(int state, Span<byte> answer, out nuint needed)
        {
            calls++;
            needed = 0;
            return XmipStatus.Panic;
        }
    }
}
