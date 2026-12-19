using Xmip.Abi.Operate;

namespace Xmip.Surface.Test;

/// <summary>Payload sizes complement counts; missing data is never zero.</summary>
public sealed class ByteThroughputTest
{
    [Theory]
    [InlineData(0D, "0 B")]
    [InlineData(999D, "999 B")]
    [InlineData(1000D, "1 KB")]
    [InlineData(1500000D, "1.5 MB")]
    [InlineData(1000000000D, "1 GB")]
    [InlineData(1000000000000D, "1 TB")]
    [InlineData(1000000000000000D, "1 PB")]
    [InlineData(1000000000000000000D, "1 EB")]
    [InlineData(null, "–")]
    public void BytesUseDecimalUnits(double? bytes, string said) =>
        Assert.Equal(said, English.ByteSize(bytes));

    [Theory]
    [InlineData(1D / 86400, "1 B/d")]
    [InlineData(23D, "23 B/s")]
    [InlineData(1D / 3600, "1 B/h")]
    [InlineData(1D / 60, "1 B/min")]
    [InlineData(1500D, "1.5 B/ms")]
    [InlineData(1500000D, "1.5 KB/ms")]
    [InlineData(1000000000D, "1 MB/ms")]
    [InlineData(1000000000000D, "1 GB/ms")]
    public void PayloadRatesChooseSizeAndTimeUnitsAtPresentation(double rate, string said) =>
        Assert.Equal(said, English.ByteRate(rate));

    [Theory]
    [InlineData(Counted.Streams, 70D, "70 streams/s")]
    [InlineData(Counted.Messages, 93D, "93 messages/s")]
    [InlineData(Counted.Journeys, 2000D, "2 journeys/ms")]
    [InlineData(Counted.Bytes, 1500000D, "1.5 KB/ms")]
    [InlineData(Counted.Streams, null, "–")]
    public void CountRatesCarryTheirQuantityBeforeTheTimeUnit(
        Counted kind, double? rate, string said) =>
        Assert.Equal(said, English.Rate(kind, rate));

    [Fact]
    public void ByteRatesUseTheSamePublicationIntervalAndRespectResets()
    {
        Figures before = Figures.None("xmip:///") with { Bytes = 1000 };
        Figures now = before with { Bytes = 11000 };
        FigureFlow flow = FigureFlow.Between(now, before, TimeSpan.FromSeconds(2));

        Assert.Equal(5000D, flow.Of(Counted.Bytes));
        Assert.True(flow.Known);
        Assert.Equal("5 B/ms", English.ByteRate(flow.Bytes));
        Assert.Null(FigureFlow.Between(before, now, TimeSpan.FromSeconds(2)).Bytes);
        Assert.Null(FigureFlow.Between(now, null, TimeSpan.FromSeconds(2)).Bytes);
        Assert.Equal("0 B/s", English.ByteRate(0D));
        Assert.Equal("rate pending", English.ByteRate(null));
    }
}
