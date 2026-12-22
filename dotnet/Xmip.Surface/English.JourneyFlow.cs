using Xmip.Operate;

namespace Xmip.Surface;

// Link measurements retain their meaning; absent measurements never become zero.
public static partial class English
{
    /// <summary>Adaptive Stream and Journey rates for the link's measured unit.</summary>
    public static string LinkRate(CommunicationLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (link.IsWitnessExchange)
        {
            return link.Rate > 0
                ? Rate(link.Rate).Replace("/", " req/", StringComparison.Ordinal)
                : "–";
        }
        bool available = link.CountsStreams ? link.HasStreamRate
            : link.CountsJourneys && link.HasJourneyRate;
        string suffix = link.CountsStreams ? "S/" : "J/";
        return available ? Rate(link.Rate).Replace("/", suffix, StringComparison.Ordinal) : "–";
    }

    /// <summary>Throughput and payload attributed to this connection.</summary>
    public static string LinkTooltip(CommunicationLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (link.IsWitnessExchange)
        {
            return $"Witness requests and renewals answered: {Figure(link.Volume)}\n"
                + $"Rate: {LinkRate(link)}";
        }
        string unit = link.CountsStreams ? "Streams" : "Journeys";
        string measured = LinkRate(link);
        string rate = !link.CountsStreams && !link.CountsJourneys
            ? "unavailable for this connection"
            : measured == "–" ? "waiting for the next observation" : measured;
        string payload = link.PayloadBytes is null ? "unavailable for this connection"
            : ByteRate(link.PayloadRate);
        return $"{unit}: {rate}\nPayload: {payload}\n"
            + "Average over the publisher's observation window; size units are decimal. "
            + "Months and years use mean durations, not calendar counts or forecasts.";
    }
}
