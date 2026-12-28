using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// What section 27's <c>xmip_document_keep_v1</c> asks .NET once a file's
/// bytes are on storage, before they take the file's place: whether whoever
/// saves it still may. Asked on the calling thread, within the call; one
/// that throws says no, for nothing may unwind into Rust.
/// </summary>
internal static class WriteAllowed
{
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int Ask(void* context)
    {
        try
        {
            // The context is the handle RuntimeDocuments.Keep holds for the call.
            unsafe
            {
                return GCHandle<Func<bool>>.FromIntPtr((nint)context).Target() ? 1 : 0;
            }
        }
#pragma warning disable CA1031 // Whatever it is, it must not unwind into Rust.
        catch (Exception)
#pragma warning restore CA1031
        {
            return 0;
        }
    }
}
