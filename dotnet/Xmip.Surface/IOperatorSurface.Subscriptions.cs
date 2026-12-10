using Xmip.Operate;

namespace Xmip.Surface;

// The subscriptions of the nodes a surface reads, listed: the
// Event subscriptions a hub holds (ADR-0065) and the Subscriptions a node
// routes by (ADR-0013). An action on one is its type's (IOperatorSurface.Actions).
public partial interface IOperatorSurface
{
    /// <summary>
    /// The Event subscriptions the nodes this surface reads hold, each by
    /// node and number, and where an act on one is left when this surface
    /// reads a publication (ADR-0065, amendment 2026-09-29). None where this
    /// surface cannot list them.
    /// </summary>
    public EventSubscriptionList EventSubscriptions()
    {
        return EventSubscriptionList.Empty;
    }

    /// <summary>
    /// The Subscriptions the nodes this surface reads route by, each by node
    /// and name, and where an act on one is left when this surface reads a
    /// publication (ADR-0013, amendment 2026-09-30). None where this surface
    /// cannot list them.
    /// </summary>
    public SubscriptionList Subscriptions()
    {
        return SubscriptionList.Empty;
    }
}
