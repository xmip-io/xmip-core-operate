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
    // A sentence fits in this; a publication is asked for again whole.
    internal const int Room = 16 * 1024;

    private readonly delegate* unmanaged[Cdecl]<
        XmipStr, XmipStr, XmipStr, XmipStr, nint*, byte*, nuint, nuint*, int> _open;
    private readonly delegate* unmanaged[Cdecl]<
        XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, nint*, byte*,
        nuint, nuint*, int> _serve;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, uint, nint*, byte*, nuint, nuint*, int>
        _openLocal;
    private readonly delegate* unmanaged[Cdecl]<
        XmipStr, XmipStr, XmipStr,
        delegate* unmanaged[Cdecl]<void*, XmipStr, byte*, nuint, nuint*, int>, void*, nint*,
        byte*, nuint, nuint*, int> _openKept;
    private readonly delegate* unmanaged[Cdecl]<
        XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, nint*, byte*, nuint, nuint*, int>
        _serveLocal;

    private readonly nint _library;

    // A remote build serves nothing (RemoteBuild): the serve side is bound
    // where the library exports it, and Serve and ServeLocal refuse otherwise.
    private readonly bool _serves;

    internal RuntimeRemotes(nint library)
    {
        _library = library;
        _open = (delegate* unmanaged[Cdecl]<
            XmipStr, XmipStr, XmipStr, XmipStr, nint*, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteOpenEntrypoint);
        _openLocal = (delegate* unmanaged[Cdecl]<
            XmipStr, uint, nint*, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteOpenLocalEntrypoint);
        _openKept = (delegate* unmanaged[Cdecl]<
            XmipStr, XmipStr, XmipStr,
            delegate* unmanaged[Cdecl]<void*, XmipStr, byte*, nuint, nuint*, int>, void*, nint*,
            byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteOpenKeptEntrypoint);
        Publication = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, ulong*, int>)
            NativeLibrary.GetExport(library, OperateAbi.RemotePublicationEntrypoint);
        Cluster = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, ulong*, int>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteClusterEntrypoint);
        Wait = (delegate* unmanaged[Cdecl]<
            nint, uint, ulong, uint, ulong*, ulong*, byte*, uint*, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteWaitEntrypoint);
        Act = (delegate* unmanaged[Cdecl]<
            nint, ulong, XmipStr, uint, XmipStr, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteActEntrypoint);
        SetSecret = (delegate* unmanaged[Cdecl]<
            nint, ulong, XmipStr, XmipStr, XmipStr, XmipStr, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.SecretEntrypoint);
        Secrets = (delegate* unmanaged[Cdecl]<nint, ulong, XmipStr, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.SecretsEntrypoint);
        End = (delegate* unmanaged[Cdecl]<nint, void>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteEndEntrypoint);
        Free = (delegate* unmanaged[Cdecl]<nint, void>)
            NativeLibrary.GetExport(library, OperateAbi.RemoteFreeEntrypoint);
        _serves = RemoteBuild.Carries(library, ServeEntrypoints);

        if (!_serves)
        {
            return;
        }

        _serveLocal = (delegate* unmanaged[Cdecl]<
            XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, nint*, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.OperateServeLocalEntrypoint);
        _serve = (delegate* unmanaged[Cdecl]<
            XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, XmipStr, nint*, byte*,
            nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.OperateServeEntrypoint);
        ServedAddress = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int>)
            NativeLibrary.GetExport(library, OperateAbi.OperateServedAddressEntrypoint);
        Post = (delegate* unmanaged[Cdecl]<nint, XmipStr, int>)
            NativeLibrary.GetExport(library, OperateAbi.OperatePostEntrypoint);
        PostCluster = (delegate* unmanaged[Cdecl]<nint, XmipStr, int>)
            NativeLibrary.GetExport(library, OperateAbi.OperatePostClusterEntrypoint);
        ServeStop = (delegate* unmanaged[Cdecl]<nint, void>)
            NativeLibrary.GetExport(library, OperateAbi.OperateServeStopEntrypoint);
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

    // The calls a remote node and a served listener make on their handles.
    internal readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, ulong*, int>
        Publication;

    internal readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, ulong*, int>
        Cluster;

    internal readonly delegate* unmanaged[Cdecl]<
        nint, uint, ulong, uint, ulong*, ulong*, byte*, uint*, byte*, nuint, nuint*, int> Wait;

    internal readonly delegate* unmanaged[Cdecl]<
        nint, ulong, XmipStr, uint, XmipStr, byte*, nuint, nuint*, int> Act;

    internal readonly delegate* unmanaged[Cdecl]<
        nint, ulong, XmipStr, XmipStr, XmipStr, XmipStr, byte*, nuint, nuint*, int> SetSecret;

    internal readonly delegate* unmanaged[Cdecl]<nint, ulong, XmipStr, byte*, nuint, nuint*, int>
        Secrets;

    internal readonly delegate* unmanaged[Cdecl]<nint, void> End;

    internal readonly delegate* unmanaged[Cdecl]<nint, void> Free;

    internal readonly delegate* unmanaged[Cdecl]<nint, byte*, nuint, nuint*, int> ServedAddress;

    internal readonly delegate* unmanaged[Cdecl]<nint, XmipStr, int> Post;

    internal readonly delegate* unmanaged[Cdecl]<nint, XmipStr, int> PostCluster;

    internal readonly delegate* unmanaged[Cdecl]<nint, void> ServeStop;

    /// <summary>
    /// The node at <paramref name="address"/>, <c>host:port</c>, presenting
    /// <paramref name="certificate"/> with <paramref name="key"/> and trusting
    /// <paramref name="anchors"/>, each PEM text; null with the runtime's
    /// refusal in <paramref name="reason"/>. Nothing is connected yet.
    /// </summary>
    public RemoteNode? Open(
        string address, string certificate, string key, string anchors, out string reason)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(anchors);

        Utf8Pack pack = new([address, certificate, key, anchors]);
        byte[] report = new byte[Room];
        nuint length = 0;
        nint handle = 0;
        int status;

        fixed (byte* data = pack.Bytes)
        fixed (byte* written = report)
        {
            unsafe
            {
                status = _open(
                    pack.Borrow(data, 0), pack.Borrow(data, 1), pack.Borrow(data, 2),
                    pack.Borrow(data, 3), &handle, written, (nuint)report.Length, &length);
            }
        }

        reason = status == 0 ? string.Empty : Said(report, length);
        return status == 0 && handle != 0 ? new RemoteNode(this, handle) : null;
    }

    /// <summary>
    /// The node at <paramref name="address"/>, <c>host:port</c>, presenting
    /// the chain <paramref name="certificate"/>, PEM, whose key its
    /// platform's keeper holds (ADR-0034, amendment 2026-10-15):
    /// <paramref name="sign"/> is asked for every signature the handshake
    /// needs — given what is signed, it answers ECDSA on P-256 with SHA-256,
    /// DER; it throws to refuse — from any thread, until the node is
    /// disposed. The node is taken where its certificate reaches
    /// <paramref name="anchors"/>. Null with the runtime's refusal in
    /// <paramref name="reason"/>. Nothing is connected yet.
    /// </summary>
    public RemoteNode? OpenKept(
        string address, string certificate, string anchors, Func<byte[], byte[]> sign,
        out string reason)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(anchors);
        ArgumentNullException.ThrowIfNull(sign);

        Utf8Pack pack = new([address, certificate, anchors]);
        byte[] report = new byte[Room];
        nuint length = 0;
        nint handle = 0;
        int status;
        GCHandle kept = GCHandle.Alloc(sign);

        fixed (byte* data = pack.Bytes)
        fixed (byte* written = report)
        {
            unsafe
            {
                status = _openKept(
                    pack.Borrow(data, 0), pack.Borrow(data, 1), pack.Borrow(data, 2),
                    &KeeperSigning.Sign, (void*)GCHandle.ToIntPtr(kept), &handle, written,
                    (nuint)report.Length, &length);
            }
        }

        reason = status == 0 ? string.Empty : Said(report, length);

        if (status == 0 && handle != 0)
        {
            return new RemoteNode(this, handle, kept);
        }

        unsafe
        {
            kept.Free();
        }

        return null;
    }

    /// <summary>
    /// Serve what is posted to it (<see cref="ServedNode.Post"/>) and the acts
    /// on the nodes of this process on an operate listener at
    /// <paramref name="listen"/>, presenting
    /// <paramref name="certificate"/> with <paramref name="key"/>, taking a
    /// surface whose certificate reaches <paramref name="anchors"/>, each
    /// proven caller holding the role of the list naming it —
    /// <paramref name="observers"/>, <paramref name="operators"/>,
    /// <paramref name="developers"/>, as a node's <c>[operate]</c> lists
    /// them — and a caller no list names none, audited as
    /// <paramref name="program"/>; null with why in
    /// <paramref name="reason"/>, a name two lists name included.
    /// </summary>
    public ServedNode? Serve(
        string listen, string certificate, string key, string anchors,
        IReadOnlyList<string> observers, IReadOnlyList<string> operators,
        IReadOnlyList<string> developers, string program, out string reason)
    {
        Serving();

        Utf8Pack pack = new([
            listen, certificate, key, anchors, Lines(observers), Lines(operators),
            Lines(developers), program]);
        byte[] report = new byte[Room];
        nuint length = 0;
        nint handle = 0;
        int status;

        fixed (byte* data = pack.Bytes)
        fixed (byte* written = report)
        {
            unsafe
            {
                status = _serve(
                    pack.Borrow(data, 0), pack.Borrow(data, 1), pack.Borrow(data, 2),
                    pack.Borrow(data, 3), pack.Borrow(data, 4), pack.Borrow(data, 5),
                    pack.Borrow(data, 6), pack.Borrow(data, 7), &handle, written,
                    (nuint)report.Length, &length);
            }
        }

        reason = status == 0 ? string.Empty : Said(report, length);
        return status == 0 && handle != 0 ? new ServedNode(this, handle) : null;
    }

    /// <summary>
    /// The node on this machine whose local endpoint is called
    /// <paramref name="endpoint"/> — a named pipe on Windows, a Unix domain
    /// socket elsewhere (ADR-0014, amendment 2026-10-13); no certificate, the
    /// node taking every call as the user this process runs as. Null with
    /// the runtime's refusal in <paramref name="reason"/>. Nothing is
    /// connected yet. Each call waits at most <paramref name="within"/>; with
    /// none, what the node declared from its <c>[tuning] local_timeout</c>,
    /// else 2 s — the runtime's rule, not this one's.
    /// </summary>
    public RemoteNode? OpenLocal(string endpoint, out string reason, TimeSpan within = default)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        uint withinMs = (uint)Math.Clamp(within.TotalMilliseconds, 0, uint.MaxValue);

        Utf8Pack pack = new([endpoint]);
        byte[] report = new byte[Room];
        nuint length = 0;
        nint handle = 0;
        int status;

        fixed (byte* data = pack.Bytes)
        fixed (byte* written = report)
        {
            unsafe
            {
                status = _openLocal(
                    pack.Borrow(data, 0), withinMs, &handle, written, (nuint)report.Length,
                    &length);
            }
        }

        reason = status == 0 ? string.Empty : Said(report, length);
        return status == 0 && handle != 0 ? new RemoteNode(this, handle) : null;
    }

    /// <summary>
    /// Serve what is posted to it and the acts on the nodes of this process
    /// on this machine's local endpoint called <paramref name="local"/>, each
    /// caller the account its process runs as, holding the role of the list
    /// naming that account — <paramref name="observers"/>,
    /// <paramref name="operators"/>, <paramref name="developers"/> — and none
    /// where no list names it, audited as <paramref name="program"/>; null
    /// with why in <paramref name="reason"/>.
    /// </summary>
    public ServedNode? ServeLocal(
        string local, IReadOnlyList<string> observers, IReadOnlyList<string> operators,
        IReadOnlyList<string> developers, string program, out string reason)
    {
        Serving();

        Utf8Pack pack = new([
            local, Lines(observers), Lines(operators), Lines(developers), program]);
        byte[] report = new byte[Room];
        nuint length = 0;
        nint handle = 0;
        int status;

        fixed (byte* data = pack.Bytes)
        fixed (byte* written = report)
        {
            unsafe
            {
                status = _serveLocal(
                    pack.Borrow(data, 0), pack.Borrow(data, 1), pack.Borrow(data, 2),
                    pack.Borrow(data, 3), pack.Borrow(data, 4), &handle, written,
                    (nuint)report.Length, &length);
            }
        }

        reason = status == 0 ? string.Empty : Said(report, length);
        return status == 0 && handle != 0 ? new ServedNode(this, handle) : null;
    }

    // A role's list as the boundary takes it: one name a line.
    private static string Lines(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return string.Join('\n', names);
    }

    // A remote build serves nothing; asked to, it says so.
    private void Serving()
    {
        if (!_serves)
        {
            throw RemoteBuild.Refused(_library, ServeEntrypoints);
        }
    }

    /// <summary>Text the runtime wrote, as far as it fit.</summary>
    internal static string Said(byte[] text, nuint length)
    {
        return Encoding.UTF8.GetString(text, 0, (int)Math.Min(length, (nuint)text.Length));
    }
}
