using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// An <see cref="EventRecord"/> crossing section 11 as one <c>XmipEvent</c>:
/// the Event, its diagnostics, name then value, and the UTF-8 of every text it
/// borrows, laid out in one buffer (<see cref="LaidText"/>) for the call.
/// </summary>
[CustomMarshaller(typeof(EventRecord), MarshalMode.ManagedToUnmanagedIn, typeof(In))]
internal static class EventRecordMarshaller
{
    /// <summary>The Event and what it borrows, in one buffer.</summary>
    internal ref struct In
    {
        private byte* _allocated;
        private XmipEvent* _raised;

        /// <summary>The stack the generator gives each call.</summary>
        public static int BufferSize => 2048;

        /// <summary>Lays <paramref name="managed"/> out.</summary>
        public void FromManaged(EventRecord managed, Span<byte> buffer)
        {
            string[] diagnostics =
                [.. managed.Diagnostics.SelectMany(pair => (string[])[pair.Key, pair.Value])];
            int pairs = Unsafe.SizeOf<XmipEvent>();
            int head = pairs + (diagnostics.Length * Unsafe.SizeOf<XmipStr>());
            int total = head + LaidText.Bytes(diagnostics) + LaidText.Bytes(
                managed.Id,
                managed.Type,
                managed.Scope,
                managed.Journey,
                managed.Message,
                managed.Stream,
                managed.Endpoint,
                managed.Module,
                managed.Artifact,
                managed.Party);
            LaidText laid = LaidText.In(buffer, total, head, out _allocated);

            unsafe
            {
                XmipStr* said = laid.At<XmipStr>(pairs);

                for (int at = 0; at < diagnostics.Length; at++)
                {
                    said[at] = laid.Lay(diagnostics[at]);
                }

                _raised = laid.At<XmipEvent>(0);
                *_raised = new XmipEvent
                {
                    Id = laid.Lay(managed.Id),
                    Type = laid.Lay(managed.Type),
                    TimeUnixNanos = managed.TimeUnixNanos,
                    Action = (int)managed.Action,
                    Outcome = (int)managed.Outcome,
                    Scope = laid.Lay(managed.Scope),
                    Journey = laid.Lay(managed.Journey),
                    Message = laid.Lay(managed.Message),
                    Stream = laid.Lay(managed.Stream),
                    Endpoint = laid.Lay(managed.Endpoint),
                    Module = laid.Lay(managed.Module),
                    Artifact = laid.Lay(managed.Artifact),
                    Party = laid.Lay(managed.Party),
                    Diagnostics = said,
                    DiagnosticsLen = (nuint)diagnostics.Length,
                };
            }
        }

        /// <summary>The Event laid out.</summary>
        public readonly XmipEvent* ToUnmanaged()
        {
            return _raised;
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
