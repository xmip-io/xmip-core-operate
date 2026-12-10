using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Counts crossing section 28.1 as an array of <c>XmipMeasurement</c>, each
/// observed at one instant, its window that instant: the measurements, then
/// the UTF-8 of every scope they borrow, laid out in one buffer
/// (<see cref="LaidText"/>) for the call.
/// </summary>
[CustomMarshaller(
    typeof(IReadOnlyList<(string Scope, Counted Counted, ulong Value, DateTimeOffset? Observed)>),
    MarshalMode.ManagedToUnmanagedIn,
    typeof(In))]
internal static class CountsMarshaller
{
    /// <summary>The measurements and what they borrow, in one buffer.</summary>
    internal ref struct In
    {
        private byte* _allocated;
        private XmipMeasurement* _measured;

        /// <summary>The stack the generator gives each call.</summary>
        public static int BufferSize => 2048;

        /// <summary>Lays <paramref name="managed"/> out.</summary>
        public void FromManaged(
            IReadOnlyList<(string Scope, Counted Counted, ulong Value, DateTimeOffset? Observed)>
                managed,
            Span<byte> buffer)
        {
            ArgumentNullException.ThrowIfNull(managed);

            int head = managed.Count * Unsafe.SizeOf<XmipMeasurement>();
            int total = head;

            foreach ((string scope, _, _, _) in managed)
            {
                total += LaidText.Bytes(scope);
            }

            LaidText laid = LaidText.In(buffer, total, head, out _allocated);

            unsafe
            {
                _measured = laid.At<XmipMeasurement>(0);

                for (int at = 0; at < managed.Count; at++)
                {
                    (string scope, Counted counted, ulong value, DateTimeOffset? seen) =
                        managed[at];
                    long observed =
                        seen is { } instant ? RuntimeScopeIndexes.UnixNanos(instant) : 0;

                    _measured[at] = new XmipMeasurement
                    {
                        Scope = laid.Lay(scope),
                        Counted = (int)counted,
                        Value = value,
                        WindowStartUnixNanos = observed,
                        WindowEndUnixNanos = observed,
                        ObservedUnixNanos = observed,
                    };
                }
            }
        }

        /// <summary>The measurements laid out.</summary>
        public readonly XmipMeasurement* ToUnmanaged()
        {
            return _measured;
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
