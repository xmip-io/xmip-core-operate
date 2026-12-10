using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

// Section 11's subscription drained, listened to and ended: the calls an
// EventSubscription makes on its handle.
public sealed partial class RuntimeEvents
{
    internal static EventDelivery Next(EventSubscription subscription, TimeSpan timeout, int max)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, 1);

        uint milliseconds = (uint)Math.Min(Math.Ceiling(timeout.TotalMilliseconds), uint.MaxValue);
        XmipStatus status = RuntimeExports.EventNext(
            subscription,
            milliseconds,
            (nuint)max,
            out EventBatchHandle batch,
            out XmipEvent* events,
            out nuint count,
            out ulong refused);

        // The Events are the batch's until it is freed, after the copy.
        using (batch)
        {
            if (status == XmipStatus.Timeout)
            {
                return EventDelivery.Nothing;
            }

            if (status == XmipStatus.State)
            {
                throw new InvalidOperationException("A listening subscription is never drained.");
            }

            EventAnswer.Refused(status, "a drain");

            EventRecord[] copied = new EventRecord[checked((int)count)];

            for (int at = 0; at < copied.Length; at++)
            {
                unsafe
                {
                    copied[at] = EventCallbacks.Copy(events + at);
                }
            }

            BatchUnheardWire unheard = NativeAnswer.Ask(
                batch,
                Listing,
                static (drained, into, out length) => RuntimeExports.EventBatchUnheard(
                    drained, into, (nuint)into.Length, out length),
                static (_, status, json) =>
                {
                    EventAnswer.Refused(status, "a list");
                    return OperateJson.Read(json, OperateJson.Default.BatchUnheardWire);
                });

            return new EventDelivery(
                copied, refused, UnheardRecord.Read(unheard.Unheard), unheard.Changed);
        }
    }

    private static EventSubscription Open(
        string program,
        string? directory,
        EventFilter? filter,
        int capacity,
        EventListening? listening)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);

        GCHandle context = listening is null ? default : GCHandle.Alloc(listening);
        Span<byte> said = stackalloc byte[Said];
        nint handle;
        nuint saidLength;
        XmipStatus status;

        // A listening subscription's context is kept by the runtime until the
        // subscription is ended, which frees it (EventSubscription).
        unsafe
        {
            status = listening is null
                ? RuntimeExports.EventSubscribe(
                    program,
                    directory ?? string.Empty,
                    filter ?? EventFilter.Everything,
                    (nuint)capacity,
                    out handle,
                    said,
                    (nuint)said.Length,
                    out saidLength)
                : RuntimeExports.EventListen(
                    program,
                    directory ?? string.Empty,
                    filter ?? EventFilter.Everything,
                    (nuint)capacity,
                    &EventCallbacks.Heard,
                    (void*)GCHandle.ToIntPtr(context),
                    out handle,
                    said,
                    (nuint)said.Length,
                    out saidLength);
        }

        if (status != XmipStatus.Ok)
        {
            if (context.IsAllocated)
            {
                unsafe
                {
                    context.Free();
                }
            }

            if (status == XmipStatus.Auth)
            {
                throw new UnauthorizedAccessException(Encoding.UTF8.GetString(
                    said[..(int)Math.Min(saidLength, (nuint)said.Length)]));
            }

            EventAnswer.Refused(status, "the subscription");
        }

        EventSubscription subscription = new(listening);

        subscription.Adopt(handle, context);
        return subscription;
    }
}
