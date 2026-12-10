using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The cluster's own authority kept in a folder, and a node's certificate
/// carried across an air gap, for every .NET surface (ADR-0034, amendment
/// 2026-10-22): <c>xmip certificate</c>, <c>New-</c>, <c>Get-</c>,
/// <c>Set-</c> and <c>Export-XmipCertificate</c>, and the desktop host's
/// Authority page. Every act, its checks and its files are the runtime's
/// (<c>xmip_operate.h</c> section 23), and the runtime's are the
/// capability's; this asks and reads the answer into a record.
/// </summary>
/// <remarks>
/// Section 23 answers in camelCase where every other section of the header
/// answers in snake_case, so each of its names of two words is named here as
/// it crosses.
/// </remarks>
public static class AuthorityCertificate
{
    /// <summary>The authority kept in <paramref name="authority"/>, made
    /// there for <paramref name="cluster"/> where none is, and the
    /// plain-HTTP address <paramref name="publish"/> it publishes its list
    /// and certificate at, where one is given.</summary>
    public static AuthorityState SetUp(
        RuntimeCertificates certificates, string authority, string cluster, string? publish)
    {
        ArgumentNullException.ThrowIfNull(certificates);
        ArgumentNullException.ThrowIfNull(cluster);

        if (!certificates.TryAuthorityName(cluster, out string? name, out string? refusal))
        {
            return State((null, $"REFUSED: {refusal}"), authority);
        }

        string arguments = JsonText.Document(writer =>
        {
            writer.WriteString("authority", authority);
            writer.WriteString("name", name);

            if (!string.IsNullOrWhiteSpace(publish))
            {
                writer.WriteString("publish", publish);
            }
        });

        return State(
            Asked(certificates, "set-up", arguments, SurfaceJson.Default.StateAnswer), authority);
    }

    /// <summary>The authority kept in <paramref name="authority"/> and every
    /// certificate it signed.</summary>
    public static AuthorityState Inspect(RuntimeCertificates certificates, string authority) =>
        State(
            Asked(
                certificates, "inspect", Arguments(("authority", authority)),
                SurfaceJson.Default.StateAnswer),
            authority);

    /// <summary>The leaf of the chain in <paramref name="certificate"/> and
    /// its standing.</summary>
    public static CertificateStanding Read(RuntimeCertificates certificates, string certificate)
    {
        (RecordAnswer? read, string refused) = Asked(
            certificates, "read", Arguments(("certificate", certificate)),
            SurfaceJson.Default.RecordAnswer);

        return read is { } it
            ? new CertificateStanding(
                it.Certificate ?? string.Empty, it.Serial ?? string.Empty,
                it.Subject ?? string.Empty, SurfaceJson.Words(it.Names), Moment(it.NotBefore),
                Moment(it.NotAfter), Moment(it.RenewAt), it.Standing ?? string.Empty,
                string.Empty)
            : new CertificateStanding(
                certificate, string.Empty, string.Empty, [], default, default, default,
                string.Empty, refused);
    }

    /// <summary>The certificate <paramref name="serial"/> the authority in
    /// <paramref name="authority"/> signed, revoked for
    /// <paramref name="reason"/> — an RFC 5280 word, <c>keyCompromise</c> —
    /// and listed at once.</summary>
    public static AuthorityRecord Revoke(
        RuntimeCertificates certificates, string authority, string serial, string reason)
    {
        (RecordAnswer? revoked, string refused) = Asked(
            certificates, "revoke",
            Arguments(("authority", authority), ("serial", serial), ("reason", reason)),
            SurfaceJson.Default.RecordAnswer);

        return revoked is { } it
            ? Record(it)
            : new AuthorityRecord(
                serial, string.Empty, [], string.Empty, default, default, default,
                string.Empty, null, string.Empty, refused);
    }

    /// <summary>The authority's certificate, <c>pem</c> or <c>der</c>, or
    /// its revocation list, <c>crl</c>, written to <paramref name="path"/>,
    /// never over a file.</summary>
    public static AuthorityExport Export(
        RuntimeCertificates certificates, string authority, string path, string format)
    {
        (ExportAnswer? written, string refused) = Asked(
            certificates, "export",
            Arguments(("authority", authority), ("path", path), ("format", format)),
            SurfaceJson.Default.ExportAnswer);

        return written is { } it
            ? new AuthorityExport(
                it.Written ?? string.Empty, it.Format ?? string.Empty, [], string.Empty)
            : new AuthorityExport(path, format, [], refused);
    }

    /// <summary>The whole authority copied into the empty folder
    /// <paramref name="folder"/>, each file private: the copy is the same
    /// authority.</summary>
    public static AuthorityExport BackUp(
        RuntimeCertificates certificates, string authority, string folder)
    {
        (ExportAnswer? copied, string refused) = Asked(
            certificates, "back-up", Arguments(("authority", authority), ("folder", folder)),
            SurfaceJson.Default.ExportAnswer);

        return copied is { } it
            ? new AuthorityExport(folder, "backup", SurfaceJson.Words(it.Copied), string.Empty)
            : new AuthorityExport(folder, "backup", [], refused);
    }

    /// <summary>A fresh key and a request for the node
    /// <paramref name="node"/>, reached by its own name and every one of
    /// <paramref name="names"/>, written into <paramref name="folder"/> on
    /// the node, to carry to the authority.</summary>
    public static CarriedRequest Request(
        RuntimeCertificates certificates, string node, IReadOnlyList<string> names,
        string folder)
    {
        ArgumentNullException.ThrowIfNull(names);

        string arguments = JsonText.Document(writer =>
        {
            writer.WriteString("node", node);
            writer.WriteStrings("names", names);
            writer.WriteString("folder", folder);
        });
        (RequestAnswer? asked, string refused) =
            Asked(certificates, "request", arguments, SurfaceJson.Default.RequestAnswer);

        return asked is { } it
            ? new CarriedRequest(
                node, it.Request ?? string.Empty, it.Key ?? string.Empty,
                SurfaceJson.Words(it.Names),
                string.Empty)
            : new CarriedRequest(node, string.Empty, string.Empty, [], refused);
    }

    /// <summary>The carried request in the file <paramref name="request"/>
    /// signed by the authority in <paramref name="authority"/> for ninety
    /// days, where it asks for exactly <paramref name="names"/> when any are
    /// given; the chain written to <paramref name="written"/> where a file
    /// is named, never over one.</summary>
    public static CarriedSigned Sign(
        RuntimeCertificates certificates, string authority, string request,
        IReadOnlyList<string> names, string? written)
    {
        ArgumentNullException.ThrowIfNull(names);

        string arguments = JsonText.Document(writer =>
        {
            writer.WriteString("authority", authority);
            writer.WriteString("request", request);
            writer.WriteStrings("names", names);

            if (written is not null)
            {
                writer.WriteString("out", written);
            }
        });
        (SignAnswer? signed, string refused) =
            Asked(certificates, "sign", arguments, SurfaceJson.Default.SignAnswer);

        return signed is { } it
            ? new CarriedSigned(
                request, it.Serial ?? string.Empty, SurfaceJson.Words(it.Names),
                Moment(it.NotAfter),
                written, it.Chain ?? string.Empty, string.Empty)
            : new CarriedSigned(request, string.Empty, [], default, null, string.Empty, refused);
    }

    /// <summary>The chain in the file <paramref name="certificate"/>
    /// imported into the node's <paramref name="folder"/>, the one its
    /// request was made in, once every check holds.</summary>
    public static CarriedImport Import(
        RuntimeCertificates certificates, string certificate, string folder)
    {
        (ImportAnswer? imported, string refused) = Asked(
            certificates, "import", Arguments(("certificate", certificate), ("folder", folder)),
            SurfaceJson.Default.ImportAnswer);

        return imported is { } it
            ? new CarriedImport(
                it.Certificate ?? string.Empty, it.Key ?? string.Empty,
                it.Anchors ?? string.Empty, it.Serial ?? string.Empty, Moment(it.NotAfter),
                Moment(it.RenewAt), it.AnchorFingerprint ?? string.Empty, it.AnchorTaken,
                string.Empty)
            : new CarriedImport(
                string.Empty, string.Empty, string.Empty, string.Empty, default, default,
                string.Empty, false, refused);
    }

    // One act asked: the answer read as its shape, or the refusal said in
    // words.
    private static (T? Answer, string Refused) Asked<T>(
        RuntimeCertificates certificates, string act, string arguments, JsonTypeInfo<T> shape)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(certificates);

        return certificates.TryAuthority(act, arguments, out string? answer, out string? refused)
            ? (JsonSerializer.Deserialize(answer, shape), string.Empty)
            : (null, $"REFUSED: {refused}");
    }

    // An act's arguments that are texts alone, each under its name.
    private static string Arguments(params ReadOnlySpan<(string Name, string Value)> given)
    {
        (string Name, string Value)[] each = given.ToArray();

        return JsonText.Document(writer =>
        {
            foreach ((string name, string value) in each)
            {
                writer.WriteString(name, value);
            }
        });
    }

    private static AuthorityState State(
        (StateAnswer? Answer, string Refused) asked, string authority)
    {
        if (asked.Answer is not { } it)
        {
            return new AuthorityState(
                authority, string.Empty, default, default, string.Empty, string.Empty, 0,
                default, 0, [], asked.Refused);
        }

        AuthorityRecord[] issued = [.. (it.Issued ?? []).Select(Record)];

        return new AuthorityState(
            it.Authority ?? string.Empty, it.Subject ?? string.Empty, Moment(it.NotBefore),
            Moment(it.NotAfter), it.Fingerprint ?? string.Empty, it.Published ?? string.Empty,
            it.List?.Number ?? 0, Moment(it.List?.NextUpdate ?? 0), it.List?.Revoked ?? 0,
            issued, string.Empty);
    }

    private static AuthorityRecord Record(RecordAnswer it)
    {
        bool isRevoked = it.Revoked is not null;
        string standing = it.Standing ?? (isRevoked ? "revoked" : string.Empty);

        return new AuthorityRecord(
            it.Serial ?? string.Empty, it.Subject ?? string.Empty, SurfaceJson.Words(it.Names),
            it.Purpose ?? string.Empty, Moment(it.NotBefore), Moment(it.NotAfter),
            Moment(it.RenewAt), standing,
            it.Revoked is { } revoked ? Moment(revoked.At) : null,
            it.Revoked?.Reason ?? string.Empty,
            string.Empty);
    }

    private static DateTimeOffset Moment(long seconds) =>
        DateTimeOffset.FromUnixTimeSeconds(seconds);

    // The authority as set-up and inspect answer it.
    internal sealed record StateAnswer(
        string? Authority,
        string? Subject,
        [property: JsonPropertyName("notBefore")] long NotBefore,
        [property: JsonPropertyName("notAfter")] long NotAfter,
        string? Fingerprint,
        string? Published,
        RevocationAnswer? List,
        RecordAnswer[]? Issued);

    // Its revocation list.
    internal sealed record RevocationAnswer(
        long Number, [property: JsonPropertyName("nextUpdate")] long NextUpdate, int Revoked);

    // One certificate as read, revoke and the register answer it.
    internal sealed record RecordAnswer(
        string? Certificate,
        string? Serial,
        string? Subject,
        string?[]? Names,
        string? Purpose,
        [property: JsonPropertyName("notBefore")] long NotBefore,
        [property: JsonPropertyName("notAfter")] long NotAfter,
        [property: JsonPropertyName("renewAt")] long RenewAt,
        string? Standing,
        RevokedAnswer? Revoked);

    // When and why a certificate was revoked.
    internal sealed record RevokedAnswer(long At, string? Reason);

    // What export and back-up wrote.
    internal sealed record ExportAnswer(string? Written, string? Format, string?[]? Copied);

    // A carried request made.
    internal sealed record RequestAnswer(string? Request, string? Key, string?[]? Names);

    // A carried request signed.
    internal sealed record SignAnswer(
        string? Serial,
        string?[]? Names,
        [property: JsonPropertyName("notAfter")] long NotAfter,
        string? Chain);

    // A carried certificate imported.
    internal sealed record ImportAnswer(
        string? Certificate,
        string? Key,
        string? Anchors,
        string? Serial,
        [property: JsonPropertyName("notAfter")] long NotAfter,
        [property: JsonPropertyName("renewAt")] long RenewAt,
        [property: JsonPropertyName("anchorFingerprint")] string? AnchorFingerprint,
        [property: JsonPropertyName("anchorTaken")] bool AnchorTaken);
}
