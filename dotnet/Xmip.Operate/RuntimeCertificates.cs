using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 19 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: a
/// person's certificate (ADR-0034, amendment 2026-10-15). A key and a
/// request naming the person made, which every build carries, the phone's
/// too; and a request signed by the authority a node's
/// <c>[provision.operator]</c> names, which only a node's build carries —
/// asked of a remote build, it is refused in words (<see cref="RemoteBuild"/>).
/// Where the key never leaves its platform's keeper, the request is made in
/// two halves around the keeper's signature, <see cref="TryInformation"/> and
/// <see cref="TryAssemble"/>, which every build carries too, so no surface
/// writes DER. Section 22 beside it: a node's key and certificate issued by
/// the cluster's own authority, <see cref="TryIssue"/>, a node's build only.
/// Section 23 beside them: the authority kept in a folder and a node's
/// certificate carried across an air gap, <see cref="TryAuthority"/>, a
/// node's build only.
/// The rules are <c>xmip-core-provision</c>'s; nothing here keeps one.
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed partial class RuntimeCertificates
{
    private readonly nint _library;

    // What only a node's build exports, each looked for once at load.
    private readonly bool _signs;
    private readonly bool _issues;
    private readonly bool _keepsAuthority;
    private readonly bool _signsFiles;
    private readonly bool _names;

    internal RuntimeCertificates(nint library)
    {
        _library = library;
        _signs = RemoteBuild.Carries(library, [OperateAbi.OperatorSignEntrypoint]);
        _issues = RemoteBuild.Carries(library, [OperateAbi.NodeIssueEntrypoint]);
        _keepsAuthority = RemoteBuild.Carries(library, [OperateAbi.AuthorityEntrypoint]);
        _signsFiles = RemoteBuild.Carries(library, [OperateAbi.OperatorSignFileEntrypoint]);
        _names = RemoteBuild.Carries(library, [OperateAbi.AuthorityNameEntrypoint]);
    }

    /// <summary>The symbols every build exports.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.OperatorRequestEntrypoint,
        OperateAbi.OperatorInformationEntrypoint,
        OperateAbi.OperatorAssembleEntrypoint,
        OperateAbi.OperatorKeepEntrypoint,
    ];

    /// <summary>The symbols only a node's build exports.</summary>
    public static IReadOnlyList<string> NodeEntrypoints { get; } =
        [
            OperateAbi.OperatorSignEntrypoint, OperateAbi.NodeIssueEntrypoint,
            OperateAbi.AuthorityEntrypoint,
        ];

    /// <summary>
    /// A fresh key and an operator's request for <paramref name="person"/>,
    /// written by the runtime into <paramref name="folder"/> as private
    /// files — the key never enters this process's memory — and the paths of
    /// the two files: <paramref name="key"/>, <c>PRIVATE KEY</c> PEM, and
    /// <paramref name="request"/>, <c>CERTIFICATE REQUEST</c> PEM. Or, where
    /// the runtime refuses the name or a file is there already, false with
    /// its sentence in <paramref name="refusal"/> and nothing written.
    /// </summary>
    public bool TryRequest(
        string person,
        string folder,
        [NotNullWhen(true)] out string? key,
        [NotNullWhen(true)] out string? request,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(folder);

        key = null;
        request = null;

        XmipStatus status = Written(
            (Person: person, Folder: folder),
            static (asked, into, out length) => RuntimeExports.OperatorRequest(
                asked.Person, asked.Folder, into, (nuint)into.Length, out length),
            out string text);

        if (!Answer(status, text, out string? answer, out refusal))
        {
            return false;
        }

        RequestWrittenWire written =
            OperateJson.Read(answer, OperateJson.Default.RequestWrittenWire);
        key = OperateJson.Text(written.Key);
        request = OperateJson.Text(written.Request);
        return true;
    }

    /// <summary>
    /// What an operator's request for <paramref name="person"/> signs over a
    /// key its platform's keeper holds, DER: <paramref name="publicKey"/> as
    /// the keeper hands it — <c>SubjectPublicKeyInfo</c> DER, or the bare
    /// uncompressed point. The keeper signs these bytes and
    /// <see cref="TryAssemble"/> makes the request; or false with the
    /// runtime's sentence in <paramref name="refusal"/>.
    /// </summary>
    public bool TryInformation(
        string person,
        byte[] publicKey,
        [NotNullWhen(true)] out byte[]? information,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(publicKey);

        (XmipStatus status, byte[] bytes) = Bytes(
            (Person: person, Key: publicKey),
            static (asked, into, out length) => RuntimeExports.OperatorInformation(
                asked.Person, asked.Key, into, (nuint)into.Length, out length));

        if (status == XmipStatus.Ok)
        {
            information = bytes;
            refusal = null;
            return true;
        }

        information = null;
        refusal = NativeAnswer.Refused(status, Encoding.UTF8.GetString(bytes));
        return false;
    }

    /// <summary>
    /// The request, <c>CERTIFICATE REQUEST</c> PEM, that
    /// <paramref name="information"/> and the keeper's
    /// <paramref name="signature"/> over it — ECDSA with SHA-256, DER — make,
    /// the signature verified first; or false with the runtime's sentence.
    /// </summary>
    public bool TryAssemble(
        byte[] information,
        byte[] signature,
        [NotNullWhen(true)] out string? request,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(information);
        ArgumentNullException.ThrowIfNull(signature);

        (XmipStatus status, string text) = Read(
            (Information: information, Signature: signature),
            static (asked, into, out length) => RuntimeExports.OperatorAssemble(
                asked.Information, asked.Signature, into, (nuint)into.Length, out length));

        return Answer(status, text, out request, out refusal);
    }

    /// <summary>
    /// <paramref name="text"/> — a chain the authority signed, or the anchors
    /// a surface trusts, PEM — kept whole at the file <paramref name="path"/>
    /// by the runtime: written beside it and synced, then, where
    /// <paramref name="replace"/>, renamed over what was there; else never
    /// over a file already there. Or false with the runtime's sentence in
    /// <paramref name="refusal"/>.
    /// </summary>
    public bool TryKeep(
        string path, string text, bool replace, [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(text);

        XmipStatus status = Written(
            (Path: path, Text: text, Replace: replace ? (byte)1 : (byte)0),
            static (asked, into, out length) => RuntimeExports.OperatorKeep(
                asked.Path, asked.Text, asked.Replace, into, (nuint)into.Length, out length),
            out string said);

        return Answer(status, said, out _, out refusal);
    }

    /// <summary>
    /// The chain, PEM, leaf first, for the request <paramref name="request"/>
    /// signed by the authority the node configuration at
    /// <paramref name="configuration"/> names; or false with the runtime's
    /// sentence in <paramref name="refusal"/>, a remote build's words
    /// included.
    /// </summary>
    public bool TrySign(
        string configuration,
        string request,
        [NotNullWhen(true)] out string? chain,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(request);

        chain = null;

        if (Lacks(_signs, NodeEntrypoints, out refusal))
        {
            return false;
        }

        (XmipStatus status, string text) = Read(
            (Configuration: configuration, Request: request),
            static (asked, into, out length) => RuntimeExports.OperatorSign(
                asked.Configuration, asked.Request, into, (nuint)into.Length, out length));

        return Answer(status, text, out chain, out refusal);
    }

    /// <summary>
    /// A fresh key and certificate for the node <paramref name="node"/>,
    /// issued by the authority kept in <paramref name="authority"/> — made
    /// there, called <paramref name="name"/>, where none is — for every one
    /// of <paramref name="names"/> and the node's own, written by the
    /// runtime into <paramref name="folder"/> as <c>node.pem</c>,
    /// <c>node.key</c> and <c>anchors.pem</c>, private files, and their
    /// paths; or false with the runtime's sentence in
    /// <paramref name="refusal"/>, a remote build's words included.
    /// </summary>
    public bool TryIssue(
        string authority,
        string name,
        string node,
        IReadOnlyList<string> names,
        string folder,
        [NotNullWhen(true)] out NodeIssued? issued,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(folder);

        issued = null;

        if (Lacks(_issues, NodeEntrypoints, out refusal))
        {
            return false;
        }

        XmipStatus status = Written(
            (Authority: authority, Name: name, Node: node, Names: string.Join(',', names),
                Folder: folder),
            static (asked, into, out length) => RuntimeExports.NodeIssue(
                asked.Authority,
                asked.Name,
                asked.Node,
                asked.Names,
                asked.Folder,
                into,
                (nuint)into.Length,
                out length),
            out string text);

        if (!Answer(status, text, out string? answer, out refusal))
        {
            return false;
        }

        NodeIssuedWire written = OperateJson.Read(answer, OperateJson.Default.NodeIssuedWire);
        issued = new NodeIssued(
            OperateJson.Text(written.Certificate),
            OperateJson.Text(written.Key),
            OperateJson.Text(written.Anchors));
        return true;
    }

    /// <summary>
    /// The act <paramref name="act"/> on the cluster's authority, or on a
    /// node's certificate carried across an air gap, its
    /// <paramref name="arguments"/> a JSON object: the runtime's answer, JSON,
    /// in <paramref name="answer"/>; or false with its sentence in
    /// <paramref name="refusal"/>, a remote build's words included
    /// (section 23).
    /// </summary>
    public bool TryAuthority(
        string act,
        string arguments,
        [NotNullWhen(true)] out string? answer,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(act);
        ArgumentNullException.ThrowIfNull(arguments);

        answer = null;

        if (Lacks(_keepsAuthority, NodeEntrypoints, out refusal))
        {
            return false;
        }

        // Asked again at its length as every read is: an inspect's register
        // may outgrow the first room, and a set-up answers as inspect does.
        (XmipStatus status, string text) = Read(
            (Act: act, Arguments: arguments),
            static (asked, into, out length) => RuntimeExports.Authority(
                asked.Act, asked.Arguments, into, (nuint)into.Length, out length));

        return Answer(status, text, out answer, out refusal);
    }
}
