using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 17 of <c>include/xmip_operate.h</c>, crossed by P/Invoke
/// (ADR-0014, amendments 2026-10-12 and 2026-10-13): a node reached at its
/// operate listener over gRPC — at its address inside Xmip's mutual TLS, or
/// on this machine at its local endpoint — its publication or the cluster's
/// view it gathers read and followed, an action asked of it on objects of its own — and this
/// process's node served on an operate listener of its own. The
/// connection, the follow and its recovery loop, the gate and every word
/// are the runtime's; this binds each call once and decides none of it.
/// </summary>
public sealed class RuntimeRemotes
{
    // Why an open, a serve or a wait was refused is a sentence this long or
    // less; asked once, as asking again would open again.
    internal const int Report = 16 * 1024;

    private readonly nint _library;

    // A remote build serves nothing (RemoteBuild): the serve side is called
    // where the library exports it, and TryServe and TryServeLocal refuse
    // otherwise.
    private readonly bool _serves;

    internal RuntimeRemotes(nint library)
    {
        _library = library;
        _serves = RemoteBuild.Carries(library, ServeEntrypoints);
    }

    /// <summary>The client's symbols, each of which a runtime must export,
    /// its remote build too.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.RemoteOpenEntrypoint,
        OperateAbi.RemoteOpenKeptEntrypoint,
        OperateAbi.RemoteOpenLocalEntrypoint,
        OperateAbi.RemotePublicationEntrypoint,
        OperateAbi.RemoteClusterEntrypoint,
        OperateAbi.RemoteWaitEntrypoint,
        OperateAbi.RemoteActEntrypoint,
        OperateAbi.SecretEntrypoint,
        OperateAbi.SecretsEntrypoint,
        OperateAbi.RemoteEndEntrypoint,
        OperateAbi.RemoteFreeEntrypoint,
    ];

    /// <summary>The serve side's symbols, which only a node's build
    /// exports.</summary>
    public static IReadOnlyList<string> ServeEntrypoints { get; } =
    [
        OperateAbi.OperateServeEntrypoint,
        OperateAbi.OperateServeLocalEntrypoint,
        OperateAbi.OperateServedAddressEntrypoint,
        OperateAbi.OperatePostEntrypoint,
        OperateAbi.OperatePostClusterEntrypoint,
        OperateAbi.OperateServeStopEntrypoint,
    ];

    /// <summary>
    /// The node at <paramref name="address"/>, <c>host:port</c>, presenting
    /// <paramref name="certificate"/> with <paramref name="key"/>, its UTF-8
    /// the caller holds and overwrites (<see cref="PinnedSecret"/>), and
    /// trusting <paramref name="anchors"/>, each PEM text, in
    /// <paramref name="remote"/>; false with the runtime's refusal in
    /// <paramref name="reason"/>. Nothing is connected yet.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "TryOpened owns the handle: it disposes it on every refusal.")]
    public bool TryOpen(
        string address,
        string certificate,
        ReadOnlySpan<byte> key,
        string anchors,
        [NotNullWhen(true)] out RemoteNode? remote,
        [NotNullWhen(false)] out string? reason)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(anchors);

        Span<byte> report = stackalloc byte[Report];
        XmipStatus status = RuntimeExports.RemoteOpen(
            address,
            certificate,
            key,
            anchors,
            out RemoteHandle handle,
            report,
            (nuint)report.Length,
            out nuint length);

        if (!TryOpened(status, handle, report, length, out RemoteHandle? opened, out reason))
        {
            remote = null;
            return false;
        }

        remote = new RemoteNode(opened);
        return true;
    }

    /// <summary>
    /// The node at <paramref name="address"/>, <c>host:port</c>, presenting
    /// the chain <paramref name="certificate"/>, PEM, whose key its
    /// platform's keeper holds (ADR-0034, amendment 2026-10-15):
    /// <paramref name="sign"/> is asked for every signature the handshake
    /// needs — given what is signed, it answers ECDSA on P-256 with SHA-256,
    /// DER; it throws to refuse — from any thread, until the node is
    /// disposed. The node is taken where its certificate reaches
    /// <paramref name="anchors"/>, in <paramref name="remote"/>. False with
    /// the runtime's refusal in <paramref name="reason"/>. Nothing is
    /// connected yet.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "TryOpened owns the handle: it disposes it on every refusal.")]
    public bool TryOpenKept(
        string address,
        string certificate,
        string anchors,
        Func<byte[], byte[]> sign,
        [NotNullWhen(true)] out RemoteNode? remote,
        [NotNullWhen(false)] out string? reason)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(anchors);
        ArgumentNullException.ThrowIfNull(sign);

        Span<byte> report = stackalloc byte[Report];
        GCHandle<Func<byte[], byte[]>> kept;
        XmipStatus status;
        RemoteHandle handle;
        nuint length;

        // The runtime keeps the keeper until the remote is freed, which
        // frees it after (KeptHandle).
        unsafe
        {
            kept = new(sign);
            status = RuntimeExports.RemoteOpenKept(
                address,
                certificate,
                anchors,
                &KeeperSigning.Sign,
                (void*)GCHandle<Func<byte[], byte[]>>.ToIntPtr(kept),
                out handle,
                report,
                (nuint)report.Length,
                out length);
        }

        if (TryOpened(status, handle, report, length, out RemoteHandle? opened, out reason))
        {
            opened.Keep(kept);
            remote = new RemoteNode(opened);
            return true;
        }

        unsafe
        {
            kept.Dispose();
        }

        remote = null;
        return false;
    }

    /// <summary>
    /// Serve what is posted to it (<see cref="ServedNode.Post"/>) and the acts
    /// on the nodes of this process on an operate listener at
    /// <paramref name="listen"/>, presenting
    /// <paramref name="certificate"/> with <paramref name="key"/>, its UTF-8
    /// the caller holds and overwrites, taking a
    /// surface whose certificate reaches <paramref name="anchors"/>, each
    /// proven caller holding the role of the list naming it —
    /// <paramref name="observers"/>, <paramref name="operators"/>,
    /// <paramref name="developers"/>, as a node's <c>[operate]</c> lists
    /// them — and a caller no list names none, audited as
    /// <paramref name="program"/>; in <paramref name="served"/>. False with
    /// why in <paramref name="reason"/>, a name two lists name and a remote
    /// build's words included.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "TryOpened owns the handle: it disposes it on every refusal.")]
    public bool TryServe(
        string listen,
        string certificate,
        ReadOnlySpan<byte> key,
        string anchors,
        IReadOnlyList<string> observers,
        IReadOnlyList<string> operators,
        IReadOnlyList<string> developers,
        string program,
        [NotNullWhen(true)] out ServedNode? served,
        [NotNullWhen(false)] out string? reason)
    {
        ArgumentNullException.ThrowIfNull(listen);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(anchors);
        ArgumentNullException.ThrowIfNull(program);

        served = null;

        if (Lacks(out reason))
        {
            return false;
        }

        Span<byte> report = stackalloc byte[Report];
        XmipStatus status = RuntimeExports.OperateServe(
            listen,
            certificate,
            key,
            anchors,
            Lines(observers),
            Lines(operators),
            Lines(developers),
            program,
            out ServedHandle handle,
            report,
            (nuint)report.Length,
            out nuint length);

        if (!TryOpened(status, handle, report, length, out ServedHandle? opened, out reason))
        {
            served = null;
            return false;
        }

        served = new ServedNode(opened);
        return true;
    }

    /// <summary>
    /// The node on this machine whose local endpoint is called
    /// <paramref name="endpoint"/> — a named pipe on Windows, a Unix domain
    /// socket elsewhere (ADR-0014, amendment 2026-10-13); no certificate, the
    /// node taking every call as the user this process runs as — in
    /// <paramref name="remote"/>. False with the runtime's refusal in
    /// <paramref name="reason"/>. Nothing is connected yet. Each call waits
    /// at most <paramref name="within"/>; with zero, what the node declared
    /// from its <c>[tuning] local_timeout</c>, else 2 s — the runtime's rule,
    /// not this one's.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "TryOpened owns the handle: it disposes it on every refusal.")]
    public bool TryOpenLocal(
        string endpoint,
        TimeSpan within,
        [NotNullWhen(true)] out RemoteNode? remote,
        [NotNullWhen(false)] out string? reason)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        Span<byte> report = stackalloc byte[Report];
        XmipStatus status = RuntimeExports.RemoteOpenLocal(
            endpoint,
            (uint)Math.Clamp(within.TotalMilliseconds, 0, uint.MaxValue),
            out RemoteHandle handle,
            report,
            (nuint)report.Length,
            out nuint length);

        if (!TryOpened(status, handle, report, length, out RemoteHandle? opened, out reason))
        {
            remote = null;
            return false;
        }

        remote = new RemoteNode(opened);
        return true;
    }

    /// <summary>
    /// Serve what is posted to it and the acts on the nodes of this process
    /// on this machine's local endpoint called <paramref name="local"/>, each
    /// caller the account its process runs as, holding the role of the list
    /// naming that account — <paramref name="observers"/>,
    /// <paramref name="operators"/>, <paramref name="developers"/> — and none
    /// where no list names it, audited as <paramref name="program"/>; in
    /// <paramref name="served"/>. False with why in
    /// <paramref name="reason"/>, a remote build's words included.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "TryOpened owns the handle: it disposes it on every refusal.")]
    public bool TryServeLocal(
        string local,
        IReadOnlyList<string> observers,
        IReadOnlyList<string> operators,
        IReadOnlyList<string> developers,
        string program,
        [NotNullWhen(true)] out ServedNode? served,
        [NotNullWhen(false)] out string? reason)
    {
        ArgumentNullException.ThrowIfNull(local);
        ArgumentNullException.ThrowIfNull(program);

        served = null;

        if (Lacks(out reason))
        {
            return false;
        }

        Span<byte> report = stackalloc byte[Report];
        XmipStatus status = RuntimeExports.OperateServeLocal(
            local,
            Lines(observers),
            Lines(operators),
            Lines(developers),
            program,
            out ServedHandle handle,
            report,
            (nuint)report.Length,
            out nuint length);

        if (!TryOpened(status, handle, report, length, out ServedHandle? opened, out reason))
        {
            served = null;
            return false;
        }

        served = new ServedNode(opened);
        return true;
    }

    /// <summary>Text the runtime wrote, as far as it fit.</summary>
    internal static string Said(ReadOnlySpan<byte> text, nuint length)
    {
        return Encoding.UTF8.GetString(text[..(int)Math.Min(length, (nuint)text.Length)]);
    }

    // What an open or a serve answered: the handle where it holds one, else
    // the runtime's report, the handle given back.
    private static bool TryOpened<THandle>(
        XmipStatus status,
        THandle handle,
        ReadOnlySpan<byte> report,
        nuint length,
        [NotNullWhen(true)] out THandle? opened,
        [NotNullWhen(false)] out string? reason)
        where THandle : SafeHandle
    {
        if (status == XmipStatus.Ok && !handle.IsInvalid)
        {
            opened = handle;
            reason = null;
            return true;
        }

        handle.Dispose();
        opened = null;
        reason = status == XmipStatus.Ok ? "the runtime handed no handle" : Said(report, length);
        return false;
    }

    // A role's list as the boundary takes it: one name a line.
    private static string Lines(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return string.Join('\n', names);
    }

    // A remote build serves nothing; asked to, it says so.
    private bool Lacks([NotNullWhen(true)] out string? reason)
    {
        reason = _serves ? null : RemoteBuild.Refusal(_library, ServeEntrypoints);
        return reason is not null;
    }
}
