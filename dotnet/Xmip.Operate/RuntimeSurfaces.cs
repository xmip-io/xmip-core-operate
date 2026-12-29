using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>Section 28.2 of <c>include/xmip_operate.h</c>: a surface — a
/// published snapshot or a node's operate listener — opened, read, followed
/// and asked to act; <c>operate::surface</c>, the one the command line reads
/// in Rust (ADR-0052, amendment 2026-11-18). Opening never fails: a surface
/// that reaches nothing says why on every answer.</summary>
public sealed class RuntimeSurfaces
{
    internal RuntimeSurfaces()
    {
        NotActed = Said(RuntimeExports.SurfaceNotActed);
        Unnamed = Said(RuntimeExports.SurfaceUnnamed);
    }

    /// <summary>The symbols it binds, each of which a runtime exports, its
    /// remote build too.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.SurfaceSnapshotEntrypoint,
        OperateAbi.SurfaceLocalEntrypoint,
        OperateAbi.SurfaceRemoteEntrypoint,
        OperateAbi.SurfaceRemoteKeptEntrypoint,
        OperateAbi.SurfaceFreeEntrypoint,
        OperateAbi.SurfaceSourceEntrypoint,
        OperateAbi.SurfaceAnswersEntrypoint,
        OperateAbi.SurfaceStandingEntrypoint,
        OperateAbi.SurfacePublishedEntrypoint,
        OperateAbi.SurfaceReadEntrypoint,
        OperateAbi.SurfaceWaitEntrypoint,
        OperateAbi.SurfaceWakeEntrypoint,
        OperateAbi.SurfaceActEntrypoint,
        OperateAbi.SurfaceControlEntrypoint,
        OperateAbi.SurfaceFailedEntrypoint,
        OperateAbi.SurfaceSecretsEntrypoint,
        OperateAbi.SurfaceAuditEntrypoint,
        OperateAbi.SurfaceSetSecretEntrypoint,
        OperateAbi.SurfaceDebuggerEntrypoint,
        OperateAbi.SurfaceSetBreakpointEntrypoint,
        OperateAbi.SurfacePausedJourneyEntrypoint,
        OperateAbi.SurfaceDecidedEntrypoint,
        OperateAbi.SurfaceNamedEntrypoint,
        OperateAbi.SurfaceUnlistedEntrypoint,
        OperateAbi.SurfacePortAtEntrypoint,
        OperateAbi.SurfaceRemoteRefusalEntrypoint,
        OperateAbi.SurfaceLocalRefusalEntrypoint,
        OperateAbi.SurfaceNotActedEntrypoint,
        OperateAbi.SurfaceUnnamedEntrypoint,
    ];

    /// <summary>Why a snapshot takes no act, in the runtime's words.</summary>
    public string NotActed { get; }

    /// <summary>What a local surface naming no node says on every answer.</summary>
    public string Unnamed { get; }

    /// <summary>The surface over the publication at <paramref name="path"/>.</summary>
    public SurfaceNode Snapshot(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return Opened(RuntimeExports.SurfaceSnapshot(path, 0, out SurfaceHandle surface), surface);
    }

    /// <summary>The surface over the node on this machine at its local
    /// endpoint <paramref name="endpoint"/> — none where it is empty — each
    /// call waiting at most <paramref name="within"/>, zero for what the node
    /// declared.</summary>
    public SurfaceNode Local(string endpoint, TimeSpan within = default)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        uint bound = (uint)Math.Clamp(within.TotalMilliseconds, 0, uint.MaxValue);
        return Opened(
            RuntimeExports.SurfaceLocal(endpoint, bound, out SurfaceHandle surface), surface);
    }

    /// <summary>The surface over the node at <paramref name="address"/>,
    /// presenting the PEM files the paths name — null where none is — and
    /// trusting the anchors there.</summary>
    public SurfaceNode Remote(
        string address, string? certificate, string? key, string? anchors)
    {
        ArgumentNullException.ThrowIfNull(address);

        XmipStatus status = RuntimeExports.SurfaceRemote(
            address,
            certificate ?? string.Empty,
            key ?? string.Empty,
            anchors ?? string.Empty,
            out SurfaceHandle surface);
        return Opened(status, surface);
    }

    /// <summary>The surface over the node at <paramref name="address"/>,
    /// presenting the chain at <paramref name="certificate"/>, whose key the
    /// keeper called <paramref name="keeper"/> holds: <paramref name="sign"/>
    /// is asked every signature — given what is signed, ECDSA on P-256 with
    /// SHA-256, DER; it throws to refuse — from any thread, until the surface
    /// is disposed; trusting the anchors at <paramref name="anchors"/>.</summary>
    public SurfaceNode RemoteKept(
        string address, string certificate, string? anchors, string keeper,
        Func<byte[], byte[]> sign)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(keeper);
        ArgumentNullException.ThrowIfNull(sign);

        GCHandle<Func<byte[], byte[]>> kept;
        XmipStatus status;
        SurfaceHandle surface;

        // The runtime keeps the keeper until the surface is freed, which
        // frees it after (KeptHandle).
        unsafe
        {
            kept = new(sign);
            status = RuntimeExports.SurfaceRemoteKept(
                address,
                certificate,
                anchors ?? string.Empty,
                keeper,
                &KeeperSigning.Sign,
                (void*)GCHandle<Func<byte[], byte[]>>.ToIntPtr(kept),
                out surface);
        }

        if (status == XmipStatus.Ok && !surface.IsInvalid)
        {
            surface.Keep(kept);
            return new SurfaceNode(surface);
        }

        unsafe
        {
            kept.Dispose();
        }

        return Opened(status, surface);
    }

    /// <summary>The surface <paramref name="asked"/> names over the host's
    /// <c>[Xmip]</c> table <paramref name="table"/>, both JSON: true with
    /// the choice in <paramref name="decided"/>, false with the refusal.</summary>
    public bool TryDecided(
        string asked,
        string table,
        [NotNullWhen(true)] out string? decided,
        [NotNullWhen(false)] out string? refusal)
    {
        return RuntimeDesign.TryCall(
            RuntimeExports.SurfaceDecided, asked, table, out decided, out refusal);
    }

    /// <summary>The files a remote surface presents, <paramref name="asked"/>
    /// as JSON, checked: true with
    /// <c>{"certificate","key","anchors","kept"}</c> in
    /// <paramref name="named"/>, false with the refusal.</summary>
    public bool TryNamed(
        string asked,
        [NotNullWhen(true)] out string? named,
        [NotNullWhen(false)] out string? refusal)
    {
        return RuntimeDesign.TryCall(
            RuntimeExports.SurfaceNamed, asked, string.Empty, out named, out refusal);
    }

    /// <summary>The files the host's <c>[Xmip]</c> table
    /// <paramref name="table"/> names, else the environment
    /// <paramref name="asked"/> hands — <c>{"base","environment","kept"}</c>,
    /// both JSON — checked: true with
    /// <c>{"certificate","key","anchors","kept"}</c> in
    /// <paramref name="named"/>, false with the refusal.</summary>
    public bool TryNamed(
        string asked,
        string table,
        [NotNullWhen(true)] out string? named,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(table);

        return RuntimeDesign.TryCall(
            RuntimeExports.SurfaceNamed, asked, table, out named, out refusal);
    }

    /// <summary>What a list of failed Messages that is none says, asked as
    /// JSON; empty for a list.</summary>
    public string Unlisted(string asked)
    {
        return RuntimeDesign.Said(RuntimeExports.SurfaceUnlisted, asked, string.Empty);
    }

    /// <summary>The node and Send Port <paramref name="scope"/> is at, as
    /// <c>{"node","port"}</c>.</summary>
    public string PortAt(string scope)
    {
        return RuntimeDesign.Said(RuntimeExports.SurfacePortAt, scope, string.Empty);
    }

    /// <summary>Why <c>--remote</c> with <paramref name="address"/> after it
    /// is refused; null where it is not.</summary>
    public string? RemoteRefusal(string? address)
    {
        return Refusal(RuntimeExports.SurfaceRemoteRefusal, address);
    }

    /// <summary>Why <c>--local</c> with <paramref name="endpoint"/> after it
    /// is refused; null where it is not.</summary>
    public string? LocalRefusal(string? endpoint)
    {
        return Refusal(RuntimeExports.SurfaceLocalRefusal, endpoint);
    }

    // An opening never fails but by a defect: a surface that reaches nothing
    // says why on every answer.
    private static SurfaceNode Opened(XmipStatus status, SurfaceHandle surface)
    {
        if (status != XmipStatus.Ok)
        {
            surface.Dispose();
            throw new InvalidOperationException(
                $"the runtime answered a surface's opening with {status}");
        }

        return new SurfaceNode(surface);
    }

    private static string Said(RuntimeExports.TextAnswer export)
    {
        return RuntimeDesign.Said(export, string.Empty, string.Empty);
    }

    // The runtime says nothing where a choice is not refused.
    private static string? Refusal(RuntimeExports.TextAnswer export, string? chosen)
    {
        string said = RuntimeDesign.Said(export, chosen ?? string.Empty, string.Empty);
        return said.Length == 0 ? null : said;
    }
}
