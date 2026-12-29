using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 7 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: the rules
/// a surface calls instead of keeping its own. Scope containment, a scope's
/// parts, and the node and stage it is on are <c>node::Scope</c>'s, and
/// the one wildcard over scopes <c>node::wildcard</c>'s; the
/// stage words, whether a stage pauses and what a thing at it is called are
/// <c>node::Stage</c>'s, the role words and their parse
/// <c>node::NodeRole</c>'s, and a run's node entry <c>node::Capability</c>'s; a
/// mood's word, its color name, the rollup and the worst-first order are
/// <c>observe::Health</c>'s and <c>observe::Standing</c>'s; a counted kind's
/// word and what a stage counts are <c>observe::Counted</c>'s, and a
/// published capability record <c>observe::capability</c>'s. The runtime's
/// library forwards each, and <see cref="RuntimeExports"/> declares each once
/// for every .NET surface (ADR-0052 and ADR-0027, amendments 2026-09-24).
/// Section 8, a publication read by the runtime, is
/// <see cref="Publications"/>; section 9, a program's audit record, is
/// <see cref="Audit"/>; section 10, the cluster's <c>cluster.xmip</c> read,
/// edited and sliced, is <see cref="Design"/>; section 11, Events
/// subscribed, is <see cref="Events"/>; section 12, the technologies the
/// runtime carries, is <see cref="Catalogue"/>; section 13, a System
/// Process declared, is <see cref="Processes"/>; section 20, a database's
/// schema upgraded, is <see cref="Databases"/>; section 25, every Report
/// listed and one opened, is <see cref="Reports"/>; section 26, a module
/// library probed, is <see cref="Modules"/>; section 27, a configuration
/// document read, written and set, is <see cref="Documents"/>.
/// </summary>
/// <remarks>
/// Pure calls: none reads the snapshot or holds a table, so one instance
/// serves a whole process from any thread and is never released. What it
/// answers is copied out at once; nothing borrowed outlives the call. A
/// library that is the runtime's remote build, the phone's, carries sections
/// 7, 8, 9, 17's client, 18, 19's request and 27 only: each node's binding here,
/// sections 10 to 16, 20, 21, 25 and 26, is then null and
/// <see cref="Refusal"/> says why; 17's serving and 19's signing answer false
/// with the same words (<see cref="RemoteBuild"/>).
/// </remarks>
// Text a call holds is encoded into stack buffers the encoder then fills;
// zeroing them first is wasted on a path a board takes thousands of times.
[SkipLocalsInit]
public sealed partial class RuntimeRules
{
    // A scope or a word is short. Up to this many bytes it is encoded on the
    // stack, because a board compares thousands of records at a time.
    private const int Small = 512;

    // The library, for the words a remote build refuses a section in.
    private readonly nint _library;

    private RuntimeRules(nint library, string path)
    {
        Source = path;
        _library = library;
        Publications = new PublicationReader();
        Audit = new RuntimeAudit();
        Design = Node(library, RuntimeDesign.Entrypoints) ? new RuntimeDesign() : null;
        Integration = Node(library, RuntimeIntegration.Entrypoints)
            ? new RuntimeIntegration()
            : null;
        Events = Node(library, RuntimeEvents.Entrypoints) ? new RuntimeEvents() : null;
        Catalogue = Node(library, RuntimeCatalogue.Entrypoints) ? new RuntimeCatalogue() : null;
        Processes = Node(library, RuntimeProcesses.Entrypoints) ? new RuntimeProcesses() : null;
        EventSubscriptions = Node(library, RuntimeEventSubscriptions.Entrypoints)
            ? new RuntimeEventSubscriptions()
            : null;
        Subscriptions = Node(library, RuntimeSubscriptions.Entrypoints)
            ? new RuntimeSubscriptions()
            : null;
        DeadMessages = Node(library, RuntimeDeadMessages.Entrypoints)
            ? new RuntimeDeadMessages()
            : null;
        Messages = Node(library, RuntimeMessages.Entrypoints) ? new RuntimeMessages() : null;
        Instances = Node(library, RuntimeInstances.Entrypoints) ? new RuntimeInstances() : null;
        Databases = Node(library, RuntimeDatabases.Entrypoints) ? new RuntimeDatabases() : null;
        Reports = Node(library, RuntimeReports.Entrypoints) ? new RuntimeReports() : null;
        Modules = Node(library, RuntimeModules.Entrypoints) ? new RuntimeModules() : null;
        Documents = new RuntimeDocuments();
        ScopeIndexes = new RuntimeScopeIndexes();
        Surfaces = new RuntimeSurfaces();
        Sentences = new RuntimeWords();
        Actions = new RuntimeActions();
        Drawing = new RuntimeDrawing();
        SecurityRoles = new RuntimeSecurityRoles(library);
        Hosting = Node(library, RuntimeSecureSurface.Entrypoints)
            ? new RuntimeSecureSurface(SecurityRoles)
            : null;
        Remotes = new RuntimeRemotes(library);
        Certificates = new RuntimeCertificates(library);
        StageWords = Words(
            static (_, words, out needed) =>
                RuntimeExports.StageWords(words, (nuint)words.Length, out needed));
        RoleWords = Words(
            static (_, words, out needed) =>
                RuntimeExports.RoleWords(words, (nuint)words.Length, out needed));
    }

    /// <summary>The library these rules were loaded from.</summary>
    public string Source { get; }

    /// <summary>The stage words, in message-path order — the segments a
    /// scope names a stage by: <c>node::Stage::WORDS</c>, read once when the
    /// library loads.</summary>
    public IReadOnlyList<string> StageWords { get; }

    /// <summary>The words a node may declare, its roles —
    /// <c>node::NodeRole::WORDS</c>, read once when the library loads
    /// (ADR-0056, amendment 2026-10-01).</summary>
    public IReadOnlyList<string> RoleWords { get; }

    /// <summary>Section 7's, section 8's, section 9's, section 17's client,
    /// section 18's, section 19's request, section 27's and section 32's symbols, each of
    /// which a runtime must export, its remote build too. Sections 10 to 16,
    /// section 17's serve side, section 19's signing and sections 25 and 26
    /// are a node's, bound where the library exports them
    /// (<see cref="RemoteBuild"/>).</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.HealthRolledEntrypoint,
        OperateAbi.CountedWordEntrypoint,
        OperateAbi.CountedMeaningEntrypoint,
        OperateAbi.StageCountedEntrypoint,
        OperateAbi.StagePausableEntrypoint,
        OperateAbi.StageLocationEntrypoint,
        OperateAbi.StageTitleEntrypoint,
        OperateAbi.CapabilityPublishedEntrypoint,
        OperateAbi.CapabilityEntryEntrypoint,
        .. PublicationReader.Entrypoints,
        .. RuntimeAudit.Entrypoints,
        .. RuntimeRemotes.Entrypoints,
        .. RuntimeSecurityRoles.Entrypoints,
        .. RuntimeCertificates.Entrypoints,
        .. RuntimeDocuments.Entrypoints,
        .. RuntimeScopeIndexes.Entrypoints,
        .. RuntimeSurfaces.Entrypoints,
        .. RuntimeWords.Entrypoints,
        .. RuntimeDrawing.Entrypoints,
        OperateAbi.ScopeContainsEntrypoint,
        OperateAbi.ScopeMatchesEntrypoint,
        OperateAbi.ScopePartsEntrypoint,
        OperateAbi.ScopeNodeEntrypoint,
        OperateAbi.StageWordsEntrypoint,
        OperateAbi.RoleWordsEntrypoint,
        OperateAbi.RoleDeclaredEntrypoint,
        OperateAbi.RoleStagesEntrypoint,
        OperateAbi.RolePurposeEntrypoint,
        OperateAbi.HealthWordEntrypoint,
        OperateAbi.HealthColorEntrypoint,
        OperateAbi.HealthMeaningEntrypoint,
        OperateAbi.HealthNamedEntrypoint,
        OperateAbi.HealthOrderEntrypoint,
    ];

    /// <summary>Load the runtime's library and bind section 7 in
    /// <paramref name="rules"/>; or false with why in
    /// <paramref name="reason"/>: there is none, it does not load, this
    /// process calls another, or it lacks one of
    /// <see cref="Entrypoints"/>.</summary>
    public static bool TryLoad(
        string path,
        [NotNullWhen(true)] out RuntimeRules? rules,
        [NotNullWhen(false)] out string? reason)
    {
        rules = null;

        if (!NativeRuntime.TryLoad(path, out nint library, out reason))
        {
            return false;
        }

        foreach (string entrypoint in Entrypoints)
        {
            if (!NativeLibrary.TryGetExport(library, entrypoint, out _))
            {
                reason = $"{path} does not export {entrypoint}";
                return false;
            }
        }

        rules = new RuntimeRules(library, path);
        return true;
    }

    // Copied out of borrows that are the library's static words or bytes the
    // caller still holds.
    private static string[] Read(ReadOnlySpan<XmipStr> words)
    {
        unsafe
        {
            return PublicationEntries.Words(words);
        }
    }

    // The stage words and the role words, read once as the library loads.
    private static string[] Words(NativeAnswer.Asking<byte, XmipStr> words)
    {
        return NativeAnswer.Ask<byte, XmipStr, string[]>(
            0, Deep, words, static (_, status, found) => Check(status) ? Read(found) : []);
    }

    // A node's binding, where the library exports all of it; a remote build
    // leaves it out, and its property refuses in words (RemoteBuild).
    private static bool Node(nint library, IReadOnlyList<string> entrypoints)
    {
        return RemoteBuild.Carries(library, entrypoints);
    }

    // Any other status is a runtime breaking section 7's promise, not an
    // answer. True, so a reader can say Check(status) ? read : none.
    private static bool Check(XmipStatus status) =>
        status == XmipStatus.Ok
            ? true
            : throw new InvalidOperationException(
                $"the runtime answered a section 7 rule with {status}");
}
