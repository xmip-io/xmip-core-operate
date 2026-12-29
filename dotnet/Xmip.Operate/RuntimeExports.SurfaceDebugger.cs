using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

internal static partial class RuntimeExports
{
    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceDebuggerEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceDebugger(
        SurfaceHandle surface, ulong caller, string input, string argument,
        Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfaceSetBreakpointEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfaceSetBreakpoint(
        SurfaceHandle surface, ulong caller, string input, string argument,
        Span<byte> answer, nuint capacity, out nuint length);

    [LibraryImport(Library, EntryPoint = OperateAbi.SurfacePausedJourneyEntrypoint,
        StringMarshalling = StringMarshalling.Custom,
        StringMarshallingCustomType = typeof(XmipStrMarshaller))]
    internal static safe partial XmipStatus SurfacePausedJourney(
        SurfaceHandle surface, ulong caller, string input, string argument,
        Span<byte> answer, nuint capacity, out nuint length);
}
