
namespace Xmip.Operate;

// From and to of everything a publication draws, asked of the runtime while
// its handle is open (section 8, xmip_publication_from_to_v1): the one rule
// is observe's, and nothing here works a path out.
public sealed partial class PublicationReader
{
    // A thing's from and to, by the scope it is drawn at: a node, a Receive
    // Location, a Subscription, a Send Port. A scope beneath one of the last
    // three has its from and to; beneath a node, only theirs carry traffic
    // (FromTo.Beneath, TopologySnapshot.Paths).
    private static Dictionary<string, FromTo> Paths(
        PublicationHandle publication, IEnumerable<TopologyNode> nodes)
    {
        Dictionary<string, FromTo> paths = [with(StringComparer.Ordinal)];

        foreach (string scope in nodes
            .Select(node => node.Scope)
            .Where(scope => scope.Length > 0)
            .Distinct(StringComparer.Ordinal))
        {
            FromTo said = Said(publication, scope);

            if (said.Hops.Count > 0)
            {
                paths[scope] = said;
            }
        }

        return paths;
    }

    // One scope's from and to, read from the JSON it writes.
    private static FromTo Said(PublicationHandle publication, string scope)
    {
        return NativeAnswer.Ask(
            (Handle: publication, Scope: scope),
            Listing,
            static (state, into, out length) => RuntimeExports.PublicationFromTo(
                state.Handle, state.Scope, into, (nuint)into.Length, out length),
            static (_, status, json) => Check(status) ? FromTo.Parse(json) : FromTo.None);
    }
}
