namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeDrawing"/> crosses section 32 of <c>xmip_operate.h</c>.
/// The way a line takes is tested in Rust, where it is written
/// (<c>observe::topology::drawn_line</c>); these prove the crossing.
/// </summary>
public sealed class RuntimeDrawingTest
{
    private static readonly DrawnBox[] s_boxes =
    [
        new(0D, 0D, 56D, 30D, Outside: false, Crossed: false),
        new(400D, 0D, 56D, 30D, Outside: false, Crossed: false),
        new(200D, 0D, 0D, 0D, Outside: false, Crossed: true),
    ];

    private static RuntimeDrawing Drawing => RuntimeRulesTest.Rules.Drawing;

    [Fact]
    public void EachLineIsDrawnInTheOrderAskedWithItsPointsAndItsReach()
    {
        IReadOnlyList<DrawnLine> lines = Drawing.Lines(
            s_boxes,
            [
                new(0, 1, DrawnWay.Around, [0.5D, 1D]),
                new(2, 1, DrawnWay.Straight, []),
            ]);

        Assert.Equal(2, lines.Count);
        Assert.Equal("M 60 0 C 200 0 200 0 340 0", lines[0].Path);
        Assert.Equal([[200D, 0D], [340D, 0D]], lines[0].Points);
        Assert.Equal([60D, 0D, 340D, 0D], lines[0].Reach);
        Assert.Equal("M 200 0 L 340 0", lines[1].Path);
    }

    [Fact]
    public void ALineToABoxThatIsNotThereIsRefusedInTheRuntimesWords()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(
            () => Drawing.Lines(s_boxes, [new(0, 9, DrawnWay.Down, [])]));

        Assert.Contains("box 9", refused.Message, StringComparison.Ordinal);
    }
}
