using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>Route labels say Journeys, with measured payload throughput in their tooltip.</summary>
public sealed class JourneyFlowTest
{
    [Fact]
    public void RateUsesTheRuntimeTimeUnitAndTooltipKeepsPayloadUnitsAndAvailability()
    {
        CommunicationLink route = new("route", "from", "to", CommunicationPattern.SendReceive,
            TopologyOrigin.Both, "tcp", HealthState.Fine, 100, 1D / 30D, 0, 0, 0, "configured",
            CountsJourneys: true, HasJourneyRate: true, PayloadBytes: 15000, PayloadRate: 1500D);
        CommunicationLink external = route with
        {
            CountsJourneys = false,
            HasJourneyRate = false,
            CountsStreams = true,
            HasStreamRate = true,
        };
        Assert.Equal("2S/min", English.LinkRate(external));
        Assert.Contains("Streams: 2S/min", English.LinkTooltip(external));
        Assert.Equal("–", English.LinkRate(external with { HasStreamRate = false }));
        Assert.Equal("2J/min", English.LinkRate(route));
        Assert.Contains("Journeys: 2J/min", English.LinkTooltip(route));
        Assert.Contains("Payload: 1.5 B/ms", English.LinkTooltip(route));
        Assert.Equal("–", English.LinkRate(route with { HasJourneyRate = false }));
        Assert.Contains("unavailable", English.LinkTooltip(route with { PayloadBytes = null }));
        Assert.Equal("–", English.LinkRate(route with { CountsJourneys = false }));
        Assert.Equal("0J/s", English.LinkRate(route with { Rate = 0 }));
        Assert.Equal("34J/s", English.LinkRate(route with { Rate = 34 }));
        Assert.Equal("1.2J/ms", English.LinkRate(route with { Rate = 1234 }));
    }
}
