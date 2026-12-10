using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// An <see cref="EventFilter"/> crossing section 11 as one
/// <c>XmipEventFilter</c>: the filter, its types and its outcomes, and the
/// UTF-8 of every text it borrows, laid out in one buffer (<see cref="LaidText"/>)
/// for the call.
/// </summary>
[CustomMarshaller(typeof(EventFilter), MarshalMode.ManagedToUnmanagedIn, typeof(In))]
internal static class EventFilterMarshaller
{
    /// <summary>The filter and what it borrows, in one buffer.</summary>
    internal ref struct In
    {
        private byte* _allocated;
        private XmipEventFilter* _filter;

        /// <summary>The stack the generator gives each call.</summary>
        public static int BufferSize => 1024;

        /// <summary>Lays <paramref name="managed"/> out.</summary>
        public void FromManaged(EventFilter managed, Span<byte> buffer)
        {
            int types = Unsafe.SizeOf<XmipEventFilter>();
            int outcomes = types + (managed.Types.Count * Unsafe.SizeOf<XmipStr>());
            int head = outcomes + (managed.Outcomes.Count * sizeof(int));
            int total = head + LaidText.Bytes(managed.Scope, managed.Party)
                + LaidText.Bytes([.. managed.Types]);
            LaidText laid = LaidText.In(buffer, total, head, out _allocated);

            unsafe
            {
                XmipStr* typed = laid.At<XmipStr>(types);
                int* wanted = laid.At<int>(outcomes);

                for (int at = 0; at < managed.Types.Count; at++)
                {
                    typed[at] = laid.Lay(managed.Types[at]);
                }

                for (int at = 0; at < managed.Outcomes.Count; at++)
                {
                    wanted[at] = (int)managed.Outcomes[at];
                }

                _filter = laid.At<XmipEventFilter>(0);
                *_filter = new XmipEventFilter
                {
                    Types = typed,
                    TypesLen = (nuint)managed.Types.Count,
                    Outcomes = wanted,
                    OutcomesLen = (nuint)managed.Outcomes.Count,
                    Scope = laid.Lay(managed.Scope),
                    Party = laid.Lay(managed.Party),
                };
            }
        }

        /// <summary>The filter laid out.</summary>
        public readonly XmipEventFilter* ToUnmanaged()
        {
            return _filter;
        }

        /// <summary>Frees what did not fit on the stack.</summary>
        public readonly void Free()
        {
            // Null when everything fit, which NativeMemory.Free takes.
            unsafe
            {
                NativeMemory.Free(_allocated);
            }
        }
    }
}
