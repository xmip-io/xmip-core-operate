using System.Diagnostics.CodeAnalysis;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 13 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: a System
/// Process declared, the declarations that stand, and one taken away (ADR-0053
/// clause 3). The words are <c>xmip-core-node</c>'s, the file, its directory,
/// its reading and its removal <c>xmip-core-runtime</c>'s; this binds the three
/// calls once for every .NET program and for the estate's PowerShell module,
/// which write, read and remove no declaration of their own.
/// </summary>
/// <remarks>
/// Pure in the header's sense: it reads no snapshot and holds nothing, so one
/// instance serves a whole process from any thread. The list is the header's
/// JSON, in memory only (ADR-0031 clause 2), read here into
/// <see cref="ProcessStanding"/>.
/// </remarks>
public sealed class RuntimeProcesses
{
    // A file's path, or a refusal, fits in this; the list is asked for again
    // at its true length.
    private const int Written = 16 * 1024;

    internal RuntimeProcesses()
    {
    }

    /// <summary>Section 13's symbols, which a runtime must export.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.ProcessDeclareEntrypoint,
        OperateAbi.ProcessDeclarationsEntrypoint,
        OperateAbi.ProcessUndeclareEntrypoint,
    ];

    /// <summary>
    /// Declare the calling process where the node says: its
    /// <paramref name="name"/>, <paramref name="location"/> and
    /// <paramref name="purpose"/> (<c>test</c> or <c>runtime</c>), and what
    /// else it says, key then value: the file the declaration stands in, in
    /// <paramref name="file"/>, which the caller takes away where the process
    /// ends (<see cref="TryUndeclare"/>); or false with why the file could not
    /// be written in <paramref name="refusal"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The node refused the declaration:
    /// a purpose other than <c>test</c> or <c>runtime</c>, a defect of the
    /// caller's.</exception>
    [SuppressMessage("Style", "IDE0010:Add missing cases",
        Justification = "XmipStatus is extensible: a module may add values.")]
    public bool TryDeclare(
        string name,
        string location,
        string purpose,
        IReadOnlyList<KeyValuePair<string, string>>? said,
        [NotNullWhen(true)] out string? file,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(purpose);

        // Declared once: asking again would write the file again.
        XmipStatus status = NativeOnce.Ask(
            (Name: name,
                Location: location,
                Purpose: purpose,
                Said: (string[])[.. (said ?? []).SelectMany(
                    pair => (string[])[pair.Key, pair.Value])]),
            Written,
            static (state, into, out length) => RuntimeExports.ProcessDeclare(
                state.Name,
                state.Location,
                state.Purpose,
                state.Said,
                (nuint)state.Said.Length,
                into,
                (nuint)into.Length,
                out length),
            out string answer);

        switch (status)
        {
            case XmipStatus.Ok:
                file = answer;
                refusal = null;
                return true;
            case XmipStatus.Io:
                file = null;
                refusal = answer;
                return false;
            case XmipStatus.Invalid:
                throw new ArgumentException(answer, nameof(purpose));
            default:
                throw new InvalidOperationException(
                    $"the runtime answered a process declaration with {status}");
        }
    }

    /// <summary>
    /// Every declaration standing in <paramref name="directory"/> — null or
    /// empty for the directory the node names — whether or not its process
    /// still runs, which is the caller's to judge.
    /// </summary>
    public ProcessDeclarations Read(string? directory)
    {
        ProcessesWire read = NativeAnswer.Ask(
            directory ?? string.Empty,
            Written,
            static (place, into, out length) =>
                RuntimeExports.ProcessDeclarations(place, into, (nuint)into.Length, out length),
            static (_, status, json) => status == XmipStatus.Ok
                ? OperateJson.Read(json, OperateJson.Default.ProcessesWire)
                : throw new InvalidOperationException(
                    $"the runtime answered the process declarations with {status}"));

        return new ProcessDeclarations(
            OperateJson.Text(read.Directory),
            [
                .. read.Processes.Select(process => new ProcessStanding(
                    OperateJson.Text(process.File),
                    OperateJson.Text(process.Name),
                    OperateJson.Text(process.Location),
                    OperateJson.Text(process.Purpose),
                    process.Pid,
                    process.StartedUnix,
                    OperateJson.Text(process.Path),
                    process.Said.ToDictionary(
                        pair => pair.Key,
                        pair => OperateJson.Text(pair.Value),
                        StringComparer.Ordinal))),
            ]);
    }

    /// <summary>
    /// Take away the declaration standing in <paramref name="file"/>: the
    /// caller's own where its process ends, or one a listing found whose process
    /// is gone. True when it is gone, already gone included; false with the
    /// runtime's refusal of a file that is no declaration's, left where it is,
    /// or with why it could not be removed, in <paramref name="refusal"/>.
    /// </summary>
    public bool TryUndeclare(string file, [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(file);

        XmipStatus status = NativeOnce.Ask(
            file,
            Written,
            static (named, into, out length) =>
                RuntimeExports.ProcessUndeclare(named, into, (nuint)into.Length, out length),
            out string answer);

        if (status is not (XmipStatus.Ok or XmipStatus.Invalid or XmipStatus.Io))
        {
            throw new InvalidOperationException(
                $"the runtime answered a declaration's removal with {status}");
        }

        refusal = status == XmipStatus.Ok ? null : answer;
        return refusal is null;
    }
}
