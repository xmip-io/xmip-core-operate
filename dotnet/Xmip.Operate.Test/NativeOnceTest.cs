using Xmip.Abi.Module;

namespace Xmip.Operate.Test;

public sealed class NativeOnceTest
{
    [Fact]
    public void LargeActsHaveRoomForEachResultAndNeverRepeatAnAction()
    {
        int calls = 0;
        int room = NativeOnce.ActRoom(65536, 500, 30000);
        XmipStatus status = NativeOnce.Ask(0, room, Ask, out string said);

        Assert.Equal(1, calls);
        Assert.Equal(XmipStatus.Truncated, status);
        Assert.Contains("may have completed", said, StringComparison.Ordinal);

        XmipStatus Ask(int state, Span<byte> answer, out nuint needed)
        {
            calls++;
            Assert.True(answer.Length >= 530000);
            needed = (nuint)answer.Length + 1;
            return XmipStatus.Ok;
        }
    }
}
