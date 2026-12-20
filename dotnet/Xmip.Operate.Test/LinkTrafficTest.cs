using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

/// <summary>Optional per-link measurements cross the typed ABI without losing
/// availability.</summary>
public sealed class LinkTrafficTest
{
    [Fact]
    public void PayloadAndJourneyMeasurementsCrossTogetherAndOldPublicationsStayUnknown()
    {
        string scope = Xmip.Surface.Test.TestCluster.Read().Scope;
        string text = $$"""
            source = "a publisher"
            node = "{{scope}}"
            [topology]
            [[topology.links]]
            id = "measured"
            from = "first"
            to = "second"
            volume = 20
            rate = 2.0
            [topology.links.traffic]
            journeys = true
            rate_known = true
            payload_bytes = 15000
            payload_rate = 1500.0
            [[topology.links]]
            id = "external"
            from = "third"
            to = "fourth"
            volume = 75
            rate = 4.0
            [topology.links.traffic]
            streams = true
            rate_known = true
            [[topology.links]]
            id = "unknown"
            from = "first"
            to = "third"
            volume = 100
            rate = 10.0
            """;
        Assert.True(RuntimeRulesTest.Rules.Publications.TryRead(text, out Publication? read,
            out string? refusal), refusal);
        Assert.NotNull(read.Topology);
        CommunicationLink measured = read.Topology.Links[0];
        Assert.True(measured.CountsJourneys);
        Assert.True(measured.HasJourneyRate);
        Assert.Equal(15000UL, measured.PayloadBytes);
        Assert.Equal(1500D, measured.PayloadRate);
        CommunicationLink external = read.Topology.Links[1];
        Assert.True(external.CountsStreams);
        Assert.True(external.HasStreamRate);
        Assert.False(external.HasJourneyRate);
        CommunicationLink unknown = read.Topology.Links[2];
        Assert.False(unknown.CountsStreams);
        Assert.False(unknown.CountsJourneys);
        Assert.False(unknown.HasJourneyRate);
        Assert.Null(unknown.PayloadBytes);
        Assert.Null(unknown.PayloadRate);
        Assert.Contains(OperateAbi.PublicationLinkTrafficEntrypoint, PublicationReader.Entrypoints);
    }
}
