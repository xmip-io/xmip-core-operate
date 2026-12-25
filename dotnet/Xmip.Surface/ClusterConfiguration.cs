using System.Security.Cryptography;
using System.Text;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The cluster's <c>cluster.xmip</c> the desktop edits — the one configuration
/// anyone edits (ADR-0031, amendment 2026-10-05: <i>node TOML files shall
/// not be edited, only cluster TOML files</i>). It holds the text and what
/// the runtime answers of it; it holds no configuration rule. Its views are
/// <c>xmip_cluster_views_v1</c>'s, every edit is made by
/// <c>xmip_cluster_edit_v1</c>, which keeps comments and layout and refuses
/// an edit that would leave a node unable to read its slice, and whether
/// the file is good is <c>xmip_validate_v1</c>'s, node by node.
/// </summary>
public sealed class ClusterConfiguration
{
    // The errno flock refuses a lock already held with, EWOULDBLOCK, which is
    // EAGAIN: 11 on Linux and Android, 35 on macOS and the BSDs (Held).
    private static readonly int s_wouldBlock =
        (OperatingSystem.IsLinux() || OperatingSystem.IsAndroid()) ? 11 : 35;

    // Begun here: there was no file, or nothing in it, so it is a cluster's
    // file being written and may be edited before it declares a node.
    private readonly bool _begun;

    // The file as this editor last read or wrote it, as its SHA-256; empty
    // where there was no file. A save compares the disk against it, so an
    // edit made elsewhere meanwhile is never overwritten unseen — the VS Code
    // designer refuses an edit on the same ground, by the document's version.
    private string _read;
    private readonly string _originalCluster;

    private ClusterConfiguration(string path, string text, bool exists, string read)
    {
        Path = path;
        Text = text;
        Exists = exists;
        _read = read;
        _begun = string.IsNullOrWhiteSpace(text);
        Views = new ConfigurationViews(string.Empty, false, []);
        Read();
        _originalCluster = Name;
    }

    /// <summary>The cluster's file.</summary>
    public string Path { get; }

    /// <summary>The text as the editor holds it, saved or not.</summary>
    public string Text { get; private set; }

    /// <summary>Whether the file is on disk.</summary>
    public bool Exists { get; private set; }

    /// <summary>Whether <see cref="Text"/> holds edits not saved yet.</summary>
    public bool Changed { get; private set; }

    /// <summary>The runtime's views of <see cref="Text"/>.</summary>
    public ConfigurationViews Views { get; private set; }

    /// <summary>Why the text cannot be edited, in the runtime's words: it is
    /// not TOML, or it is a node's own document. Empty when it can.</summary>
    public string Refusal { get; private set; } = string.Empty;

    /// <summary>Whether the text may be edited here.</summary>
    public bool Editable => Refusal.Length == 0;

    /// <summary>The cluster's name, as its <c>[service]</c> says; empty when
    /// it says none.</summary>
    public string Name => Views.Cluster;

    /// <summary>The cluster as every surface shows it: the short name the
    /// file declares, else its name, with the tooltip carrying this file
    /// (ADR-0028, amendment 2026-11-28).</summary>
    public ClusterNamed Named => new(Name, new PublishedNaming(Views.ShortName, Path));

    /// <summary>The nodes the file declares, as the runtime lists them.</summary>
    public IReadOnlyList<string> Nodes =>
        (string[])[.. Views.Of("node")?.Entries.Select(entry => entry.Name) ?? []];

    /// <summary>Open the cluster's file at <paramref name="path"/>. A file
    /// not there yet is a cluster begun here; it is written on save.</summary>
    /// <exception cref="IOException">The file is there and cannot be read.</exception>
    public static ClusterConfiguration Open(string path)
    {
        if (!File.Exists(path))
        {
            return new ClusterConfiguration(path, string.Empty, false, string.Empty);
        }

        // Read once: the text and its fingerprint are of the same bytes. The
        // file is UTF-8 (ADR-0038), decoded where it lies, a byte order mark
        // an editor left skipped; it is written back without one.
        byte[] bytes = File.ReadAllBytes(path);
        ReadOnlySpan<byte> mark = Encoding.UTF8.Preamble;
        ReadOnlySpan<byte> text = bytes;
        text = text.StartsWith(mark) ? text[mark.Length..] : text;
        return new ClusterConfiguration(
            path, Encoding.UTF8.GetString(text), true, Fingerprint(bytes));
    }

    /// <summary>Make <paramref name="edit"/> through the runtime. False, with
    /// its refusal, when the runtime refuses it; the text is then as it
    /// was.</summary>
    public bool TryEdit(ClusterEdit edit, out string refusal)
    {
        ArgumentNullException.ThrowIfNull(edit);

        if (!Editable)
        {
            refusal = Refusal;
            return false;
        }

        if (!edit.TryApply(Text, out string? edited, out string? refused))
        {
            refusal = refused;
            return false;
        }

        Text = edited;
        Changed = true;
        Read();
        refusal = string.Empty;
        return true;
    }

    /// <summary>
    /// Save the text, replacing the file whole so a reader never sees half
    /// of it. False, with why, when the file changed on disk since this
    /// editor read it — another editor saved meanwhile — or another save
    /// holds the file now, and nothing is written; <see cref="Open"/> it
    /// again to see that change. <paramref name="whileHeld"/>, when given,
    /// runs after the file is written and before the save lets go of it, so
    /// what a save does with what it wrote — slicing it for each node — is
    /// one step with the write for every Xmip writer.
    /// </summary>
    /// <exception cref="IOException">The file cannot be read or written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be written.</exception>
    public bool TryWrite(RoleContext publisher, out string refusal, Action? whileHeld = null)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        bool Allowed() => publisher.CanPublish(Name)
            && (_begun || _originalCluster == Name || publisher.CanPublish(_originalCluster));
        if (!Allowed())
        {
            refusal = "REFUSED: Developer access required for the target configuration.";
            return false;
        }

        string? directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // The check, the rename and what follows it are one step for every
        // Xmip writer: each holds <file>.lock from before the comparison
        // until it is done, so two saves never both pass the check, and an
        // older save never delivers after a newer one. A save that finds the
        // lock held is refused, not queued: the other save changes the file,
        // and this editor has to see that change.
        using FileStream? held = Hold(Path);
        if (held is null)
        {
            refusal = $"REFUSED: another save of {System.IO.Path.GetFileName(Path)} is under "
                + "way; nothing was saved. Reload it to see the other change, then edit again.";
            return false;
        }

        if (!Unchanged())
        {
            refusal = $"REFUSED: {System.IO.Path.GetFileName(Path)} changed on disk since it was "
                + "opened here; nothing was saved. Reload it to see the other change, then edit "
                + "again.";
            return false;
        }

        byte[] bytes = new UTF8Encoding(false).GetBytes(Text);
        WholeFile.Replace(Path, bytes, Allowed);

        _read = Fingerprint(bytes);
        Exists = true;
        Changed = false;
        whileHeld?.Invoke();
        refusal = string.Empty;
        return true;
    }

    /// <summary>Whether the file on disk holds exactly <see cref="Text"/>:
    /// nothing edited here since it was read or written, and nothing written
    /// there since by anyone else.</summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public bool OnDisk()
    {
        return Exists && !Changed && Unchanged();
    }

    /// <summary>The save lock of the cluster's file at
    /// <paramref name="path"/>: <c>&lt;file&gt;.lock</c>, shared with nobody
    /// and deleted when it is closed. Null when another save holds it; any
    /// other failure to open it is the caller's, as for the file
    /// itself.</summary>
    internal static FileStream? Hold(string path)
    {
        try
        {
            return new FileStream(
                $"{path}.lock",
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 1,
                FileOptions.DeleteOnClose);
        }
        catch (IOException failed) when (Held(failed, path))
        {
            return null;
        }
    }

    // Another save holds the lock: the system says so, or the file is still
    // there. Windows says a sharing or lock violation (32, 33); Linux, macOS
    // and the BSDs refuse the lock with flock's EWOULDBLOCK, which .NET
    // reports as that errno itself (11 on Linux, measured 2026-12-02; 35 on
    // macOS and the BSDs). Its existence alone is not enough: the other save
    // deletes it as it closes, which can fall between this open failing and
    // this check, and the save was then thrown rather than refused. Until
    // 2026-12-02 only Windows' codes were read, so elsewhere every refusal
    // went through that check, and a save under load was thrown.
    internal static bool Held(IOException failed, string path)
    {
        int code = failed.HResult & 0xFFFF;
        return code is 32 or 33
            || (!OperatingSystem.IsWindows() && code == s_wouldBlock)
            || File.Exists($"{path}.lock");
    }

    // Whether the disk holds the bytes this editor last read or wrote.
    private bool Unchanged()
    {
        string now = File.Exists(Path) ? Fingerprint(File.ReadAllBytes(Path)) : string.Empty;
        return string.Equals(now, _read, StringComparison.Ordinal);
    }

    private static string Fingerprint(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    // What the runtime says of the text, and whether it may be edited: a
    // node's own document is not, in the slicing's own words.
    private void Read()
    {
        if (!ConfigurationViews.TryRead(Text, out ConfigurationViews views, out string refusal))
        {
            Views = views;
            Refusal = refusal;
            return;
        }

        Views = views;
        Refusal = string.Empty;

        if (!views.IsCluster && !_begun && !NodeSlice.TrySlice(Text, null, out _, out string why))
        {
            Refusal = why;
        }
    }
}
