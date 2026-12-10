using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;

namespace Xmip.Surface;

/// <summary>The one surface a command, a cmdlet or the prompt reads: what the
/// operator stated for one invocation, over the host's document.</summary>
public static partial class SurfaceChoice
{
    /// <summary>
    /// The one surface a command, a cmdlet or the prompt reads, the line over
    /// the document: a node on another machine <paramref name="line"/> names,
    /// else a node on this one it names, else the snapshot it names, else the
    /// document's choice, the first cluster where it names several; else a
    /// <see cref="LocalOperator"/> that names no node and says so
    /// (<see cref="LocalOperator.Unnamed"/>). The runtime library
    /// <see cref="RuntimeLibrary.Stated"/> finds is what every one of them
    /// calls the runtime through, and chooses none. Not yet asked to answer, so
    /// the precedence is tested without a network. The runtime decides it
    /// (section 28.2), the one precedence the command line keeps in Rust
    /// (ADR-0052 clause 1, amendment 2026-11-18); until 2026-09-24 the
    /// executable wrote it and the prompt wrote it again.
    /// A node named on the line that gathers its cluster's view answers for
    /// the whole cluster (<see cref="ListenerOperator.Gathers"/>).
    /// </summary>
    /// <param name="line">What the operator stated for this invocation.</param>
    /// <param name="document">The host's document.</param>
    /// <param name="basePath">The directory the document's paths, and a
    /// snapshot named on the line, are written from.</param>
    /// <param name="besideExecutable">Where the runtime library lies by
    /// default: beside the executable, or beside a module pwsh loaded.</param>
    /// <exception cref="InvalidOperationException">What <see cref="Open"/>
    /// refuses.</exception>
    public static IOperatorSurface Stated(
        SurfaceLine line, IConfiguration document, string basePath, string besideExecutable)
    {
        return TryStated(
            line, document, basePath, besideExecutable,
            out IOperatorSurface? surface, out string? refusal)
            ? surface
            : throw new InvalidOperationException(refusal);
    }

    // What Stated chooses, or false with what it refuses in words.
    private static bool TryStated(
        SurfaceLine line,
        IConfiguration document,
        string basePath,
        string besideExecutable,
        [NotNullWhen(true)] out IOperatorSurface? surface,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(document);

        // Found whatever the surface: every one calls the runtime in it. A
        // caller that read its document first had it loaded by then, so a
        // library the line states is stated before the read (Answering).
        _ = RuntimeLibrary.Stated(line.Runtime, besideExecutable);

        // The precedence is the runtime's, the one the command line keeps
        // (operate::surface::choice::decided).
        return TryOpened(
            asked =>
            {
                asked.WriteString("asked", "line");
                asked.WriteString("remote", line.Remote);
                asked.WriteString("local", line.Local);
                asked.WriteString("snapshot", line.Snapshot);
            },
            document,
            basePath,
            keeper: null,
            out surface,
            out refusal);
    }

    /// <summary>
    /// The surface <see cref="Stated"/> chooses from the document at
    /// <paramref name="documentPath"/>, once it has answered: a node
    /// connected, a snapshot file present. Null with the
    /// reason otherwise — the document's refusal prefixed with its file
    /// name, or the surface's own <see cref="IOperatorSurface.Source"/> — and
    /// the surface released.
    /// The caller disposes what it gets.
    /// </summary>
    public static IOperatorSurface? Answering(
        SurfaceLine line, string documentPath, string besideExecutable, out string reason)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(documentPath);

        string basePath = Path.GetDirectoryName(Path.GetFullPath(documentPath))
            ?? besideExecutable;

        // Before the document: the runtime reads it, in this library.
        _ = RuntimeLibrary.Stated(line.Runtime, besideExecutable);

        if (!TryStated(
            line,
            TomlDocument.Read(documentPath),
            basePath,
            besideExecutable,
            out IOperatorSurface? surface,
            out string? misconfigured))
        {
            reason = $"{Path.GetFileName(documentPath)}: {misconfigured}";
            return null;
        }

        if (Answers(surface))
        {
            reason = string.Empty;
            return surface;
        }

        reason = surface.Source;
        (surface as IDisposable)?.Dispose();
        return null;
    }

    /// <summary>Whether a surface answers at all: a node, on this machine or
    /// another, answers at its operate listener; a snapshot file is there. A
    /// surface of another kind is taken at its word.</summary>
    public static bool Answers(IOperatorSurface surface)
    {
        return surface switch
        {
            ListenerOperator node => node.Connect(),
            SnapshotOperator snapshot => snapshot.Exists,
            _ => true,
        };
    }
}
