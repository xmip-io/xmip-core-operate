using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// A publication copied whole out of the runtime's handle, before it is
// freed.
public sealed partial class PublicationReader
{
    // A publication carries this many records, nodes or links or fewer,
    // nearly always: each is asked for into this many first.
    private const int Many = 256;

    // A list section 11, 14, 15, 16 or 29 writes is this long or less, nearly
    // always.
    private const int Listing = 4096;

    // A run names this many tests, nodes or roles or fewer, nearly always.
    private const int Named = 16;

    private static Publication Copied(PublicationHandle publication)
    {
        Check(RuntimeExports.PublicationHead(publication, out XmipPublicationHead head));

        XmipHealthEntry[] records = Fill<PublicationHandle, XmipHealthEntry>(
            publication,
            static (handle, into, out count) =>
                RuntimeExports.PublicationRecords(handle, into, (nuint)into.Length, out count));
        XmipMeasurement[] counts = Fill<PublicationHandle, XmipMeasurement>(
            publication,
            static (handle, into, out count) =>
                RuntimeExports.PublicationCounts(handle, into, (nuint)into.Length, out count));

        // Everything the handle lends is copied out here, before it is freed.
        unsafe
        {
            string source = head.Source.Read();

            return new Publication(
                source,
                head.Node.Read(),
                [.. records.Select(PublicationEntries.Record)],
                [.. counts.Select(PublicationEntries.Count)],
                head.HasTopology == 0 ? null : Topology(publication, head, source),
                head.HasRun == 0 ? null : Run(publication, head),
                Listed(
                    publication,
                    static (handle, into, out length) => RuntimeExports.PublicationSubscriptions(
                        handle, into, (nuint)into.Length, out length),
                    SubscriptionList.Parse),
                Listed(
                    publication,
                    static (handle, into, out length) =>
                        RuntimeExports.PublicationEventSubscriptions(
                            handle, into, (nuint)into.Length, out length),
                    EventSubscriptionList.Parse),
                Listed(
                    publication,
                    static (handle, into, out length) => RuntimeExports.PublicationDeadMessages(
                        handle, into, (nuint)into.Length, out length),
                    XmipDeadMessageList.Parse),
                Listed(
                    publication,
                    static (handle, into, out length) =>
                        RuntimeExports.PublicationFailedMessages(
                            handle, into, (nuint)into.Length, out length),
                    XmipFailedMessageList.Parse),
                Listed(
                    publication,
                    static (handle, into, out length) => RuntimeExports.PublicationInstances(
                        handle, into, (nuint)into.Length, out length),
                    WorkProcessInstanceList.Parse))
            {
                Naming = new PublishedNaming(head.ShortName.Read(), head.ClusterFile.Read()),
            };
        }
    }

    // Section 11's, 14's, 15's, 16's or 29's list over this handle, read from
    // the JSON it writes.
    private static T Listed<T>(
        PublicationHandle publication,
        NativeAnswer.Asking<PublicationHandle, byte> list,
        Func<ReadOnlySpan<byte>, T> parse)
    {
        return NativeAnswer.Ask(
            (Handle: publication, List: list, Parse: parse),
            Listing,
            static (state, into, out length) => state.List(state.Handle, into, out length),
            static (state, status, json) =>
            {
                Check(status);
                return state.Parse(json);
            });
    }

    private static TopologySnapshot Topology(
        PublicationHandle publication, XmipPublicationHead head, string source)
    {
        XmipTopologyNode[] drawn = Fill<PublicationHandle, XmipTopologyNode>(
            publication,
            static (handle, into, out count) =>
                RuntimeExports.PublicationNodes(handle, into, (nuint)into.Length, out count));
        XmipTopologyLink[] links = Fill<PublicationHandle, XmipTopologyLink>(
            publication,
            static (handle, into, out count) =>
                RuntimeExports.PublicationLinks(handle, into, (nuint)into.Length, out count));
        XmipLinkTraffic[] traffic = Fill<PublicationHandle, XmipLinkTraffic>(
            publication,
            static (handle, into, out count) =>
                RuntimeExports.PublicationLinkTraffic(handle, into, (nuint)into.Length, out count));
        if (links.Length != traffic.Length)
        {
            throw new InvalidOperationException("The runtime's link measurements disagree");
        }
        CommunicationLink[] measured = new CommunicationLink[links.Length];
        unsafe
        {
            for (int index = 0; index < links.Length; index++)
            {
                XmipLinkTraffic reading = traffic[index];
                measured[index] = PublicationEntries.Link(links[index]) with
                {
                    CountsJourneys = reading.Journeys != 0,
                    CountsStreams = reading.Streams != 0,
                    HasStreamRate = reading.HasStreamRate != 0,
                    HasJourneyRate = reading.HasJourneyRate != 0,
                    PayloadBytes = reading.HasBytes == 0 ? null : reading.PayloadBytes,
                    PayloadRate = reading.HasRate == 0 ? null : reading.PayloadRate,
                };
            }

            string drawnBy = head.TopologySource.Read();
            TopologyNode[] nodes = [.. drawn.Select(PublicationEntries.Node)];

            return new TopologySnapshot(
                nodes,
                measured,
                Operator.FromNanos(head.TopologyObservedUnixNanos),
                drawnBy.Length > 0 ? drawnBy : source,
                Paths(publication, nodes),
                Places(publication, nodes));
        }
    }

    private static PublishedRun Run(PublicationHandle publication, XmipPublicationHead head)
    {
        unsafe
        {
            return new PublishedRun(
                head.Cluster.Read(),
                Listed(publication, RunList.Tests),
                Listed(publication, RunList.Nodes),
                Listed(publication, RunList.Roles),
                Listed(publication, RunList.Capabilities),
                head.Stress.Read(),
                Listed(publication, RunList.Real));
        }
    }

    // A run's words: borrows of the handle, copied out while it is open.
    private static string[] Listed(PublicationHandle publication, RunList list)
    {
        return NativeAnswer.Ask<(PublicationHandle Handle, RunList List), XmipStr, string[]>(
            (publication, list),
            Named,
            static (state, into, out count) => RuntimeExports.PublicationRun(
                state.Handle, state.List, into, (nuint)into.Length, out count),
            static (_, status, words) =>
            {
                Check(status);

                unsafe
                {
                    return PublicationEntries.Words(words);
                }
            });
    }

    // Every entry of one of the handle's arrays, each still borrowing from
    // the handle.
    private static T[] Fill<THandle, T>(THandle handle, NativeAnswer.Asking<THandle, T> fill)
        where THandle : SafeHandle
        where T : unmanaged
    {
        return NativeAnswer.Ask<
            (THandle Handle, NativeAnswer.Asking<THandle, T> Fill), T, T[]>(
            (handle, fill),
            Many,
            static (state, into, out count) => state.Fill(state.Handle, into, out count),
            static (_, status, found) => Check(status) ? found.ToArray() : []);
    }

    // Any other status is a runtime breaking section 8's promise, not an
    // answer. True, so a reader can say Check(status) ? read : none.
    private static bool Check(XmipStatus status) =>
        status == XmipStatus.Ok
            ? true
            : throw new InvalidOperationException(
                $"the runtime answered a section 8 read with {status}");
}
