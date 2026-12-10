using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Health records crossing section 28.1 as an array of <c>XmipHealthEntry</c>:
/// the entries, then the UTF-8 of every scope and evidence they borrow, laid
/// out in one buffer (<see cref="LaidText"/>) for the call.
/// </summary>
[CustomMarshaller(
    typeof(IReadOnlyList<HealthRecord>), MarshalMode.ManagedToUnmanagedIn, typeof(In))]
internal static class HealthEntriesMarshaller
{
    /// <summary>The entries and what they borrow, in one buffer.</summary>
    internal ref struct In
    {
        private byte* _allocated;
        private XmipHealthEntry* _entries;

        /// <summary>The stack the generator gives each call.</summary>
        public static int BufferSize => 4096;

        /// <summary>Lays <paramref name="managed"/> out.</summary>
        public void FromManaged(IReadOnlyList<HealthRecord> managed, Span<byte> buffer)
        {
            ArgumentNullException.ThrowIfNull(managed);

            int head = managed.Count * Unsafe.SizeOf<XmipHealthEntry>();
            int total = head;

            foreach (HealthRecord record in managed)
            {
                total += LaidText.Bytes(record.Scope, record.Evidence);
            }

            LaidText laid = LaidText.In(buffer, total, head, out _allocated);

            unsafe
            {
                _entries = laid.At<XmipHealthEntry>(0);

                for (int at = 0; at < managed.Count; at++)
                {
                    HealthRecord record = managed[at];

                    _entries[at] = new XmipHealthEntry
                    {
                        Scope = laid.Lay(record.Scope),
                        Health = (int)record.State,
                        Severity = record.Severity,
                        Evidence = laid.Lay(record.Evidence),
                        ObservedUnixNanos = RuntimeScopeIndexes.UnixNanos(record.Observed),
                    };
                }
            }
        }

        /// <summary>The entries laid out.</summary>
        public readonly XmipHealthEntry* ToUnmanaged()
        {
            return _entries;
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
