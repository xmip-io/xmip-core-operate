using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// The operator boundary as <c>include/xmip_operate.h</c> declares it, crossed
/// by P/Invoke. ADR-0012 clause 1 applies here too: the header is normative
/// and this is not; where they differ, the header is right and this is a
/// defect. One binding for every surface — the cli, the PowerShell module and
/// the GUI all hold one of these, and none of them declares a struct of its
/// own (ADR-0014, amendment of 2026-08-26). What it asks has no node behind
/// it — starting a plan and validating a document; a running node is
/// operated over gRPC at its operate listener (<see cref="RuntimeRemotes"/>;
/// ADR-0014, amendment 2026-10-13).
/// </summary>
/// <remarks>
/// Every method answers in the header's terms — a status, a record — and
/// renders nothing. Words for an operator are the surface's business.
/// </remarks>
public sealed class Operator : IDisposable
{
    private readonly XmipOperate _table;

    // Optional symbols, each looked for once at load.
    private readonly bool _starts;
    private readonly bool _validates;

    private bool _disposed;

    private Operator(nint library, XmipOperate table, string path)
    {
        _table = table;
        _starts = NativeLibrary.TryGetExport(library, OperateAbi.StartEntrypoint, out _);
        _validates = NativeLibrary.TryGetExport(library, OperateAbi.ValidateEntrypoint, out _);
        Source = path;
    }

    /// <summary>The library this table came from, for a surface to show.</summary>
    public string Source { get; }

    /// <summary>
    /// Load the runtime's native library and take its operator table in
    /// <paramref name="loaded"/>; or false with why in
    /// <paramref name="reason"/> — a surface that cannot reach a node shows
    /// that rather than an empty tree.
    /// </summary>
    public static bool TryLoad(
        string path,
        [NotNullWhen(true)] out Operator? loaded,
        [NotNullWhen(false)] out string? reason)
    {
        loaded = null;

        if (!NativeRuntime.TryLoad(path, out nint library, out reason))
        {
            return false;
        }

        if (!NativeLibrary.TryGetExport(library, OperateAbi.Entrypoint, out _))
        {
            reason = $"{path} does not export {OperateAbi.Entrypoint}";
            return false;
        }

        XmipStatus status = RuntimeExports.Operate(OperateAbi.Version, out XmipOperate table);

        if (status != XmipStatus.Ok)
        {
            reason = $"{OperateAbi.Entrypoint} refused version {OperateAbi.Version} "
                + $"with status {status}";
            return false;
        }

        loaded = new Operator(library, table, path);
        return true;
    }

    /// <summary>
    /// Start a node from its saved configuration file — as far as the runtime
    /// can today, which is read, build, validate and plan. Section 6 of the
    /// header. The table's next read shows the result either way;
    /// <see cref="XmipStatus.Unsupported"/> when this runtime does not export
    /// <see cref="OperateAbi.StartEntrypoint"/>.
    /// </summary>
    public XmipStatus Start(string configurationPath)
    {
        ArgumentNullException.ThrowIfNull(configurationPath);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);

        return _starts ? RuntimeExports.Start(configurationPath) : XmipStatus.Unsupported;
    }

    /// <summary>
    /// Validate configuration text without applying it — a proposed document,
    /// checked against the same runtime that would start it, publishing
    /// nothing. Section 6 of the header; ADR-0027 clause 9. The runtime is
    /// asked once for the report's length and once for the report, so nothing
    /// is truncated silently. <see cref="XmipStatus.Unsupported"/> when this
    /// runtime does not export <see cref="OperateAbi.ValidateEntrypoint"/>.
    /// </summary>
    public ValidationRecord Validate(string configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);

        if (!_validates)
        {
            return new ValidationRecord(XmipStatus.Unsupported, []);
        }

        // Asked first with no room: a good document answers nothing.
        return NativeAnswer.Ask(
            configuration,
            0,
            static (text, into, out length) =>
                RuntimeExports.Validate(text, into, (nuint)into.Length, out length),
            static (_, status, report) => new ValidationRecord(
                status,
                Encoding.UTF8.GetString(report).Split(
                    '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));
    }

    /// <summary>A header timestamp — nanoseconds since the Unix epoch — as a
    /// .NET time; the one conversion every binding reads a time by.</summary>
    internal static DateTimeOffset FromNanos(long nanos)
    {
        return DateTimeOffset.UnixEpoch.AddTicks(nanos / 100);
    }

    /// <summary>Release the table, then the library. After this, nothing
    /// borrowed from either is valid; twice does nothing more.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        // The table's own destructor, once, while the library is loaded.
        unsafe
        {
            if (_table.Destroy is not null)
            {
                _table.Destroy(_table.Ctx);
            }
        }
    }
}
