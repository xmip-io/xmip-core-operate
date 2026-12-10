using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>
/// What section 17's kept open and section 28.2's kept surface call back
/// into .NET on the runtime's own threads (ADR-0034, amendment 2026-10-15):
/// the keeper's signature over what a handshake signs — ECDSA on P-256 with
/// SHA-256, DER — written into the runtime's room. A keeper that throws
/// refuses the handshake with its message. Nothing may unwind into Rust.
/// </summary>
internal static class KeeperSigning
{
    // The runtime calls this from any thread while the handle lives; the
    // context is the keeper the handle frees after itself (KeptHandle).
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static XmipStatus Sign(
        void* context, XmipStr message, byte* written, nuint cap, nuint* length)
    {
        byte[] answer;
        XmipStatus status;

        try
        {
            // The context is the keeper the handle holds, and the message is
            // borrowed for this call.
            Func<byte[], byte[]>? sign;
            byte[] signed;

            unsafe
            {
                sign = GCHandle<Func<byte[], byte[]>>.FromIntPtr((nint)context).Target;
                signed = message.Len > 0
                    ? new ReadOnlySpan<byte>(message.Data, (int)message.Len).ToArray()
                    : [];
            }

            (answer, status) = sign is null
                ? ("no keeper is held for this handle"u8.ToArray(), XmipStatus.Auth)
                : (sign(signed), XmipStatus.Ok);
        }
#pragma warning disable CA1031 // A keeper refuses by throwing; nothing unwinds into Rust.
        catch (Exception refused)
#pragma warning restore CA1031
        {
            answer = Encoding.UTF8.GetBytes(refused.Message);
            status = XmipStatus.Auth;
        }

        // The runtime hands room for cap bytes at written, and length.
        unsafe
        {
            *length = (nuint)answer.Length;
            answer.AsSpan(0, (int)Math.Min((nuint)answer.Length, cap)).CopyTo(
                new Span<byte>(written, (int)cap));
        }

        return status;
    }
}
