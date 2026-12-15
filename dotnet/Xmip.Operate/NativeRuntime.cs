using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Xmip.Operate;

/// <summary>
/// The runtime's native library: its file name on this platform, and the one
/// way the Operate model loads it. <see cref="Operator"/> and
/// <see cref="RuntimeRules"/> both load through here, no host loads it any
/// other way, and every <c>[LibraryImport]</c> of <see cref="RuntimeExports"/>
/// resolves to the library loaded here (<see cref="Resolve"/>).
/// </summary>
/// <remarks>
/// <para>
/// A process calls one runtime library. Each declaration is bound to its
/// export at its first call and keeps it, so a second library would have
/// nothing to bind; a load of another path answers why it is refused, and a
/// load of the same path answers the library already loaded. Nothing loaded
/// is released: a binding outlives any table read from it.
/// </para>
/// <para>
/// The platform is asked here and nowhere else (<see cref="Loading"/>).
/// </para>
/// <para>
/// On a desktop or a server a copy is loaded, never the build output itself.
/// A loaded library is locked for as long as this process lives, and the
/// path configured in development is the runtime's own <c>target/debug</c>,
/// so every GUI left running made the next <c>cargo build</c> fail with a
/// locked .dll. The copy is read sharing write and delete, so it never
/// refuses the build writing the library at that moment either (found
/// 2026-10-12). Each process copies into a folder of its own,
/// <see cref="Directory.CreateTempSubdirectory(string)"/>'s: a name nobody
/// can guess, and elsewhere than Windows readable by this user alone.
/// Elsewhere than Windows a loaded library's file is unlinked at once and the
/// mapping stays, so the folder goes when the load is done; on Windows a
/// loaded copy cannot be deleted, so each load first sweeps the folders whose
/// copy no process holds any more (until 2026-10-15 none was removed, and 236
/// copies of 127 MB filled a Linux guest's /tmp).
/// </para>
/// <para>
/// On a phone there is no file to copy. Android carries the library inside
/// the application package, and it is loaded by its name; iOS links it
/// statically from an xcframework, and its exports are the main program's
/// (ADR-0014, amendment 2026-10-14). <c>build/Xmip.Operate.Native.props</c>
/// puts it there for a host that imports it. A path found by a surface's
/// rule names no library on a phone and is kept only to be shown.
/// </para>
/// </remarks>
public static class NativeRuntime
{
    // The prefix of a private copy's folder and the marker that owns it.
    private const string Copies = "xmip-operate";
    private const string Ownership = ".xmip-runtime-copy";

    private static readonly Lock s_gate = new();

    // The library every declaration resolves to, once loaded; 0 before.
    private static nint s_library;

    // The path it was loaded from, in full.
    private static string s_path = string.Empty;

    /// <summary>The library's file name on this platform.</summary>
    public static string FileName =>
        OperatingSystem.IsWindows()
            ? "xmip_core_operate.dll"
            : OperatingSystem.IsMacOS()
                ? "libxmip_core_operate.dylib"
                : "libxmip_core_operate.so";

    /// <summary>How this process loads the library.</summary>
    internal static NativeLoading Loading { get; } =
        For(android: OperatingSystem.IsAndroid(), ios: OperatingSystem.IsIOS());

    /// <summary>The way for a platform, with the platform in hand.</summary>
    internal static NativeLoading For(bool android, bool ios)
    {
        return ios
            ? NativeLoading.MainProgram
            : android
                ? NativeLoading.ByName
                : NativeLoading.Copy;
    }

    /// <summary>Load the runtime's library: on a desktop a copy of the one at
    /// <paramref name="path"/>, on a phone the one packaged with the
    /// application; the one this process loaded already when it is the same.
    /// False, with the reason in words, when there is none, it cannot be read
    /// now, it does not load, or this process calls another.</summary>
    internal static bool TryLoad(
        string path, out nint library, [NotNullWhen(false)] out string? reason)
    {
        using Lock.Scope held = s_gate.EnterScope();

        if (s_library != 0)
        {
            return TryLoaded(path, out library, out reason);
        }

        bool loaded = Loading switch
        {
            NativeLoading.MainProgram => TryMainProgram(out library, out reason),
            NativeLoading.ByName => TryByName(out library, out reason),
            NativeLoading.Copy => TryCopy(path, out library, out reason),
            _ => throw new UnreachableException($"No way to load the runtime: {Loading}."),
        };

        if (loaded)
        {
            s_path = Path.GetFullPath(path);
            Volatile.Write(ref s_library, library);
        }

        return loaded;
    }

    /// <summary>What every declaration of <see cref="RuntimeExports"/>
    /// resolves to: the library loaded, which nothing calls before it is
    /// (<see cref="RuntimeRules.TryLoad"/>, <see cref="Operator.TryLoad"/>).
    /// Any other name is the platform's to find.</summary>
    internal static nint Resolve(string name)
    {
        return string.Equals(name, RuntimeExports.Library, StringComparison.Ordinal)
            ? Volatile.Read(ref s_library)
            : 0;
    }

    // A load after the first: the same library where it is the same one, as a
    // phone's always is; else why another is not taken, in the words a first
    // load would have used where it is no library at all.
    private static bool TryLoaded(
        string path, out nint library, [NotNullWhen(false)] out string? reason)
    {
        library = s_library;
        reason = null;
        if (Loading != NativeLoading.Copy || Same(Path.GetFullPath(path), s_path))
        {
            return true;
        }

        library = 0;

        if (!TryCopy(path, out nint other, out reason))
        {
            return false;
        }

        // Loaded only to say it is a library; nothing binds to it. A copy on
        // Windows stays for the sweep.
        NativeLibrary.Free(other);
        reason = $"{path} is not the runtime library this process calls, {s_path}: a " +
            "process calls one, each call bound to it once. Start another process for it.";
        return false;
    }

    private static bool Same(string path, string loaded)
    {
        return string.Equals(
            path,
            loaded,
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal);
    }

    private static bool TryMainProgram(out nint library, [NotNullWhen(false)] out string? reason)
    {
        library = NativeLibrary.GetMainProgramHandle();
        reason = null;
        return true;
    }

    private static bool TryByName(out nint library, [NotNullWhen(false)] out string? reason)
    {
        if (!NativeLibrary.TryLoad(
            FileName, typeof(NativeRuntime).Assembly, searchPath: null, out library))
        {
            reason = $"{FileName} is not packaged with this application";
            return false;
        }

        reason = null;
        return true;
    }

    private static bool TryCopy(
        string path, out nint library, [NotNullWhen(false)] out string? reason)
    {
        library = 0;

        // No library at the path is the common miss, said without an
        // exception; the catch below is for the race and for a file that
        // cannot be read.
        if (!File.Exists(path))
        {
            reason = $"no runtime library at {path}";
            return false;
        }

        if (OperatingSystem.IsWindows())
        {
            Sweep();
        }

        DirectoryInfo folder = Directory.CreateTempSubdirectory(Copies + "-");
        string copy = Path.Combine(folder.FullName, Path.GetFileName(path));
        bool loaded;

        try
        {
            // Held until the load has mapped it, and let go before the folder
            // is removed, which a held copy refuses on Windows. Only the copy
            // throws here; the load answers.
            using FileStream guard = Copied(path, copy);
            File.WriteAllText(Path.Combine(folder.FullName, Ownership), string.Empty);
            loaded = NativeLibrary.TryLoad(copy, out library);
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException)
        {
            Remove(folder.FullName);
            reason = unread is FileNotFoundException or DirectoryNotFoundException
                ? $"no runtime library at {path}"
                : $"{path} could not be read: {unread.Message}";
            return false;
        }

        if (!loaded || !OperatingSystem.IsWindows())
        {
            Remove(folder.FullName);
        }

        reason = loaded ? null : $"{path} could not be loaded";
        return loaded;
    }

    // The library at path copied to copy, and the copy held open for reading,
    // without delete sharing, from its first byte until the load has mapped
    // it: a sweep in another process deletes every copy nobody holds, and a
    // copy written and not yet loaded was one. The caller owns what is
    // returned; on a failure nothing stays open.
    private static FileStream Copied(string path, string copy)
    {
        using FileStream source = new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using FileStream target = new(
            copy, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite);
        FileStream guard = new(copy, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        try
        {
            source.CopyTo(target);
            return guard;
        }
        catch
        {
            guard.Dispose();
            throw;
        }
    }

    // Every process's marked folder of copies whose copy nobody holds. The
    // marker is written with the copy held, so another sweep cannot remove
    // a folder between its creation and loading its library.
    private static void Sweep()
    {
        foreach (string earlier in Directory.EnumerateDirectories(
            Path.GetTempPath(), Copies + "*"))
        {
            if (File.Exists(Path.Combine(earlier, Ownership)))
            {
                Remove(earlier);
            }
        }
    }

    // A folder of copies, where nothing holds them; a copy a process still has
    // loaded refuses, and it and its folder wait for a later sweep. File.Delete
    // has no form that answers rather than throws.
    private static void Remove(string folder)
    {
        bool kept = false;

        try
        {
            foreach (string copy in Directory.EnumerateFiles(folder))
            {
                if (Path.GetFileName(copy) == Ownership)
                {
                    continue;
                }

                try
                {
                    File.Delete(copy);
                }
                catch (Exception held) when (held is IOException or UnauthorizedAccessException)
                {
                    kept = true;
                }
            }

            if (kept)
            {
                return;
            }

            File.Delete(Path.Combine(folder, Ownership));
            Directory.Delete(folder);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
            // A sweep in another process took it first, or wrote into it.
        }
    }
}
