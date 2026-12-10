using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 11 of the header: Events subscribed, drained, listened to and
// published (RuntimeEvents), and the subscriptions an operator lists and
// acts on (RuntimeEventSubscriptions). What a batch answers is a borrow of
// it, good until it is freed.
internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.EventSubscribeEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus EventSubscribe(
        string program,
        string directory,
        [MarshalUsing(typeof(EventFilterMarshaller))] EventFilter filter,
        nuint capacity,
        out nint subscription,
        Span<byte> said,
        nuint saidCapacity,
        out nuint saidLength);

    [LibraryImport(Library, EntryPoint = OperateAbi.EventNextEntrypoint)]
    internal static safe partial XmipStatus EventNext(
        EventSubscription subscription,
        uint milliseconds,
        nuint max,
        out EventBatchHandle batch,
        out XmipEvent* events,
        out nuint count,
        out ulong refused);

    // Unsafe: the caller vouches the batch is the runtime's and freed once
    // (EventBatchHandle).
    [LibraryImport(Library, EntryPoint = OperateAbi.EventBatchFreeEntrypoint)]
    internal static unsafe partial void EventBatchFree(nint batch);

    // Unsafe: the runtime keeps the context and calls heard with it on its
    // own thread until the subscription is ended; the caller vouches the
    // context stays good until then (EventSubscription).
    [LibraryImport(Library, EntryPoint = OperateAbi.EventListenEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static unsafe partial XmipStatus EventListen(
        string program,
        string directory,
        [MarshalUsing(typeof(EventFilterMarshaller))] EventFilter filter,
        nuint capacity,
        delegate* unmanaged[Cdecl]<void*, XmipEvent*, void> heard,
        void* context,
        out nint subscription,
        Span<byte> said,
        nuint saidCapacity,
        out nuint saidLength);

    // Unsafe: the caller vouches the subscription is the runtime's and ended
    // once (EventSubscription).
    [LibraryImport(Library, EntryPoint = OperateAbi.EventUnsubscribeEntrypoint)]
    internal static unsafe partial void EventUnsubscribe(nint subscription);

    [LibraryImport(Library, EntryPoint = OperateAbi.EventPublishEntrypoint)]
    internal static safe partial XmipStatus EventPublish(
        [MarshalUsing(typeof(EventRecordMarshaller))] EventRecord raised, out nuint delivered);

    // Unsafe: the runtime keeps the context and asks decide with it until
    // another policy is handed; the caller vouches the context stays good
    // until then (RuntimeEvents.AuthorizeBy).
    [LibraryImport(Library, EntryPoint = OperateAbi.EventAuthorizeEntrypoint)]
    internal static unsafe partial XmipStatus EventAuthorize(
        delegate* unmanaged[Cdecl]<void*, XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, int> decide,
        void* context);

    [LibraryImport(Library, EntryPoint = OperateAbi.EventBatchUnheardEntrypoint)]
    internal static safe partial XmipStatus EventBatchUnheard(
        EventBatchHandle batch, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.EventUnheardEntrypoint)]
    internal static safe partial XmipStatus EventUnheard(
        Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.EventSubscriptionsEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus EventSubscriptions(
        string node, Span<byte> json, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.EventSubscriptionActEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus EventSubscriptionAct(
        ulong id, uint action, string who, Span<byte> said, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.PublicationEventSubscriptionsEntrypoint)]
    internal static safe partial XmipStatus PublicationEventSubscriptions(
        PublicationHandle publication, Span<byte> json, nuint capacity, out nuint length);
}
