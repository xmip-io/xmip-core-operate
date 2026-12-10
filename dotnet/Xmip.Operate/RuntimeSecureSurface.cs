using System.Diagnostics.CodeAnalysis;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 21 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: a web
/// host's secure surface, protected by Xmip itself (ADR-0009, amendment
/// 2026-10-21). A host hands the protection of its connections to the
/// runtime and keeps HTTP: <see cref="TryOpen"/> gives a
/// <see cref="SecureSurfaceListener"/> whose sessions a web server reads and
/// writes, the <see cref="Protection"/> a parameter, and <see cref="TryIssue"/>
/// issues the host a certificate under an authority kept in a folder. The
/// handshake, the anchors' verdict and every word are <c>xmip-core-library-tls</c>'s and
/// <c>xmip-core-provision</c>'s; this binds each call once.
/// </summary>
/// <remarks>A node's build only, as sections 10 to 16.</remarks>
public sealed class RuntimeSecureSurface
{
    // Where a host's files were written, or why not, fits this; asked once,
    // as asking again would find its own files there.
    private const int Issued = 16 * 1024;

    internal RuntimeSecureSurface(RuntimeSecurityRoles callers)
    {
        Callers = callers;
    }

    /// <summary>Section 21's symbols, which a node's runtime exports.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.HostIssueEntrypoint,
        OperateAbi.ListenerOpenEntrypoint,
        OperateAbi.ListenerAddressEntrypoint,
        OperateAbi.ListenerAcceptEntrypoint,
        OperateAbi.ListenerStopEntrypoint,
        OperateAbi.ListenerFreeEntrypoint,
        OperateAbi.SessionPeerEntrypoint,
        OperateAbi.CallerProvenEntrypoint,
        OperateAbi.SessionEndsEntrypoint,
        OperateAbi.SessionReadEntrypoint,
        OperateAbi.SessionWriteEntrypoint,
        OperateAbi.SessionCloseEntrypoint,
        OperateAbi.SessionFreeEntrypoint,
    ];

    // Section 18's held callers, which a session's proven caller is one of.
    internal RuntimeSecurityRoles Callers { get; }

    /// <summary>
    /// The authority kept in the folder <paramref name="authority"/> — made
    /// there, called <paramref name="name"/>, where none is kept, and signed
    /// anew as <paramref name="name"/> where it names another — and a
    /// fresh key and certificate for <paramref name="host"/> under it,
    /// written by the runtime into <paramref name="folder"/> as private files,
    /// the key never entering this process: where the chain, the key and
    /// the authority's certificate, the anchor, are. Or false with the
    /// runtime's sentence in <paramref name="refusal"/>.
    /// </summary>
    public bool TryIssue(
        string authority,
        string name,
        string host,
        string folder,
        [NotNullWhen(true)] out SecureSurfaceIssued? issued,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(folder);

        issued = null;

        XmipStatus status = NativeOnce.Ask(
            (Authority: authority, Name: name, Host: host, Folder: folder),
            Issued,
            static (asked, into, out length) => RuntimeExports.HostIssue(
                asked.Authority,
                asked.Name,
                asked.Host,
                asked.Folder,
                into,
                (nuint)into.Length,
                out length),
            out string text);

        if (status != XmipStatus.Ok)
        {
            refusal = status == XmipStatus.Invalid ? text : $"the runtime answered with {status}";
            return false;
        }

        HostIssuedWire written = OperateJson.Read(text, OperateJson.Default.HostIssuedWire);
        issued = new SecureSurfaceIssued(
            OperateJson.Text(written.Certificate),
            OperateJson.Text(written.Key),
            OperateJson.Text(written.Anchor));
        refusal = null;
        return true;
    }

    /// <summary>
    /// A listener on <paramref name="listen"/>, <c>host:port</c>, protected by
    /// <paramref name="protection"/> (<see cref="Protection.Tls"/>, the one
    /// built), presenting <paramref name="certificate"/> with
    /// <paramref name="key"/>, its UTF-8 the caller holds and overwrites
    /// (<see cref="PinnedSecret"/>), and verifying a browser's certificate
    /// against <paramref name="anchors"/>, each PEM text; a browser that
    /// presents none is let through as no one; in <paramref name="opened"/>.
    /// False with the runtime's reason.
    /// </summary>
    public bool TryOpen(
        Protection protection,
        string listen,
        string certificate,
        ReadOnlySpan<byte> key,
        string anchors,
        [NotNullWhen(true)] out SecureSurfaceListener? opened,
        [NotNullWhen(false)] out string? reason)
    {
        ArgumentNullException.ThrowIfNull(listen);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(anchors);

        Span<byte> report = stackalloc byte[RuntimeRemotes.Report];
        XmipStatus status = RuntimeExports.ListenerOpen(
            protection,
            listen,
            certificate,
            key,
            anchors,
            out ListenerHandle listener,
            report,
            (nuint)report.Length,
            out nuint length);

        if (status == XmipStatus.Ok && !listener.IsInvalid)
        {
            opened = new SecureSurfaceListener(Callers, listener);
            reason = null;
            return true;
        }

        listener.Dispose();
        opened = null;
        reason = status == XmipStatus.Ok
            ? "the runtime opened no listener"
            : RuntimeRemotes.Said(report, length);
        return false;
    }
}
