using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// The header's structs cross by value as their bytes: the generator marshals
// a struct of another assembly (XmipStr, the records) only when the runtime's
// own marshalling is off, and nothing in this assembly asks it for any.
[assembly: DisableRuntimeMarshalling]

// The resolver hands every declaration the library NativeRuntime loaded by
// its path; were it ever asked to search, it would look in System32 alone.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Xmip.Operate;

/// <summary>
/// The runtime library's exports, each declared once with
/// <c>[LibraryImport]</c> under the symbol <see cref="Xmip.Abi.Operate.OperateAbi"/>
/// names and in the shape <c>include/xmip_operate.h</c> declares (ADR-0012
/// clause 1: the header is normative, and where this differs it is the
/// defect). The generator writes each call's marshalling; text crosses
/// through <see cref="Xmip.Abi.Module.XmipStrMarshaller"/>, a list of text
/// through <see cref="Xmip.Abi.Module.XmipStrListMarshaller"/>, and a
/// buffer the runtime fills as a span pinned for the call.
/// </summary>
/// <remarks>
/// <see cref="Library"/> names no file: every declaration resolves to the
/// library <see cref="NativeRuntime"/> loaded, through the one resolver this
/// type registers before its first call. A section a remote build does not
/// carry is never called there; its binding refuses first
/// (<see cref="RemoteBuild"/>). One file per section of the header.
/// </remarks>
internal static partial class RuntimeExports
{
    /// <summary>The name every declaration gives, which
    /// <see cref="NativeRuntime.Resolve"/> answers with the library
    /// loaded.</summary>
    internal const string Library = "xmip_core_operate";

    // Before any declaration is called: a type with a static constructor runs
    // it before the first call of any of its methods.
    static RuntimeExports()
    {
        NativeLibrary.SetDllImportResolver(
            typeof(RuntimeExports).Assembly,
            static (name, _, _) => NativeRuntime.Resolve(name));
    }
}
