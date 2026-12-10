using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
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
/// library forwards each, and this binds each once for every .NET surface
/// (ADR-0052 and ADR-0027, amendments 2026-09-24). Section 8, a publication
/// read by the runtime, is <see cref="Publications"/>; section 9, a
/// program's audit record, is <see cref="Audit"/>; section 10, the
/// cluster's <c>cluster.xmip</c> read, edited and sliced, is
/// <see cref="Design"/>; section 11, Events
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
/// sections 10 to 16, 19's signing, 25 and 26, then throws an
/// <see cref="InvalidOperationException"/> saying so (<see cref="RemoteBuild"/>).
/// </remarks>
// Every call encodes its strings into stack buffers the encoder then fills;
// zeroing them first is wasted on a path a board takes thousands of times.
[SkipLocalsInit]
public sealed partial class RuntimeRules
{
    // A scope or a word is short. Up to this many bytes it is encoded on the
    // stack, because a board compares thousands of records at a time.
    private const int Small = 512;

    private readonly delegate* unmanaged[Cdecl]<XmipStr, XmipStr, byte*, int> _contains;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, XmipStr, byte*, int> _matches;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, nuint, nuint*, int> _parts;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, XmipStr*, int> _node;
    private readonly delegate* unmanaged[Cdecl]<
        XmipStr, XmipStr*, nuint, nuint*, byte*, nuint, nuint*, int> _declared;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, int> _word;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, int> _color;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, int> _healthMeaning;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, int*, int> _named;
    private readonly delegate* unmanaged[Cdecl]<XmipHealthEntry*, nuint, nuint*, int> _order;
    private readonly delegate* unmanaged[Cdecl]<int, int*, int> _rolled;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, int> _countedWord;
    private readonly delegate* unmanaged[Cdecl]<int, XmipStr*, int> _countedMeaning;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, int*, int> _stageCounted;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, byte*, int> _stagePausable;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, int> _stageLocation;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, int> _stageTitle;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, nuint, nuint*, int> _roleStages;
    private readonly delegate* unmanaged[Cdecl]<XmipStr, byte*, nuint, nuint*, int> _purpose;
    private readonly delegate* unmanaged[Cdecl]<
        XmipStr, XmipStr, XmipStr*, XmipStr*, nuint, nuint*, XmipStr*, nuint, nuint*,
        byte*, nuint, nuint*, int>
        _published;
    private readonly delegate* unmanaged[Cdecl]<
        XmipStr, XmipStr*, XmipStr*, nuint, nuint*, byte*, nuint, nuint*, int> _entry;

    // Sections 10 to 16: a node's, null in a remote build (RemoteBuild).
    private readonly nint _library;

    private RuntimeRules(nint library, string path)
    {
        Source = path;
        _contains = (delegate* unmanaged[Cdecl]<XmipStr, XmipStr, byte*, int>)
            Export(library, OperateAbi.ScopeContainsEntrypoint);
        _matches = (delegate* unmanaged[Cdecl]<XmipStr, XmipStr, byte*, int>)
            Export(library, OperateAbi.ScopeMatchesEntrypoint);
        _parts = (delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, nuint, nuint*, int>)
            Export(library, OperateAbi.ScopePartsEntrypoint);
        _node = (delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, XmipStr*, int>)
            Export(library, OperateAbi.ScopeNodeEntrypoint);
        _declared = (delegate* unmanaged[Cdecl]<
            XmipStr, XmipStr*, nuint, nuint*, byte*, nuint, nuint*, int>)
            Export(library, OperateAbi.RoleDeclaredEntrypoint);
        _word = (delegate* unmanaged[Cdecl]<int, XmipStr*, int>)
            Export(library, OperateAbi.HealthWordEntrypoint);
        _color = (delegate* unmanaged[Cdecl]<int, XmipStr*, int>)
            Export(library, OperateAbi.HealthColorEntrypoint);
        _healthMeaning = (delegate* unmanaged[Cdecl]<int, XmipStr*, int>)
            Export(library, OperateAbi.HealthMeaningEntrypoint);
        _named = (delegate* unmanaged[Cdecl]<XmipStr, int*, int>)
            Export(library, OperateAbi.HealthNamedEntrypoint);
        _order = (delegate* unmanaged[Cdecl]<XmipHealthEntry*, nuint, nuint*, int>)
            Export(library, OperateAbi.HealthOrderEntrypoint);
        _rolled = (delegate* unmanaged[Cdecl]<int, int*, int>)
            Export(library, OperateAbi.HealthRolledEntrypoint);
        _countedWord = (delegate* unmanaged[Cdecl]<int, XmipStr*, int>)
            Export(library, OperateAbi.CountedWordEntrypoint);
        _countedMeaning = (delegate* unmanaged[Cdecl]<int, XmipStr*, int>)
            Export(library, OperateAbi.CountedMeaningEntrypoint);
        _stageCounted = (delegate* unmanaged[Cdecl]<XmipStr, int*, int>)
            Export(library, OperateAbi.StageCountedEntrypoint);
        _stagePausable = (delegate* unmanaged[Cdecl]<XmipStr, byte*, int>)
            Export(library, OperateAbi.StagePausableEntrypoint);
        _stageLocation = (delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, int>)
            Export(library, OperateAbi.StageLocationEntrypoint);
        _stageTitle = (delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, int>)
            Export(library, OperateAbi.StageTitleEntrypoint);
        _roleStages = (delegate* unmanaged[Cdecl]<XmipStr, XmipStr*, nuint, nuint*, int>)
            Export(library, OperateAbi.RoleStagesEntrypoint);
        _purpose = (delegate* unmanaged[Cdecl]<XmipStr, byte*, nuint, nuint*, int>)
            Export(library, OperateAbi.RolePurposeEntrypoint);
        _published = (delegate* unmanaged[Cdecl]<
            XmipStr, XmipStr, XmipStr*, XmipStr*, nuint, nuint*, XmipStr*, nuint, nuint*,
            byte*, nuint, nuint*, int>)
            Export(library, OperateAbi.CapabilityPublishedEntrypoint);
        _entry = (delegate* unmanaged[Cdecl]<
            XmipStr, XmipStr*, XmipStr*, nuint, nuint*, byte*, nuint, nuint*, int>)
            Export(library, OperateAbi.CapabilityEntryEntrypoint);
        Publications = new PublicationReader(library);
        _library = library;
        Audit = new RuntimeAudit(library);
        Design = Node(library, RuntimeDesign.Entrypoints, () => new RuntimeDesign(library));
        Events = Node(library, RuntimeEvents.Entrypoints, () => new RuntimeEvents(library));
        Catalogue = Node(
            library, RuntimeCatalogue.Entrypoints, () => new RuntimeCatalogue(library));
        Processes = Node(
            library, RuntimeProcesses.Entrypoints, () => new RuntimeProcesses(library));
        EventSubscriptions = Node(
            library,
            RuntimeEventSubscriptions.Entrypoints,
            () => new RuntimeEventSubscriptions(library));
        Subscriptions = Node(
            library, RuntimeSubscriptions.Entrypoints, () => new RuntimeSubscriptions(library));
        DeadMessages = Node(
            library, RuntimeDeadMessages.Entrypoints, () => new RuntimeDeadMessages(library));
        Messages = Node(
            library, RuntimeMessages.Entrypoints, () => new RuntimeMessages(library));
        Instances = Node(
            library, RuntimeInstances.Entrypoints, () => new RuntimeInstances(library));
        Databases = Node(
            library, RuntimeDatabases.Entrypoints, () => new RuntimeDatabases(library));
        Reports = Node(library, RuntimeReports.Entrypoints, () => new RuntimeReports(library));
        Modules = Node(library, RuntimeModules.Entrypoints, () => new RuntimeModules(library));
        Documents = new RuntimeDocuments(library);
        ScopeIndexes = new RuntimeScopeIndexes(library);
        Surfaces = new RuntimeSurfaces(library);
        Sentences = new RuntimeWords(library);
        Actions = new RuntimeActions(library);
        SecurityRoles = new RuntimeSecurityRoles(library);
        RuntimeSecurityRoles callers = SecurityRoles;
        Hosting = Node(
            library,
            RuntimeSecureSurface.Entrypoints,
            () => new RuntimeSecureSurface(library, callers));
        Remotes = new RuntimeRemotes(library);
        Certificates = new RuntimeCertificates(library);

        delegate* unmanaged[Cdecl]<XmipStr*, nuint, nuint*, int> words =
            (delegate* unmanaged[Cdecl]<XmipStr*, nuint, nuint*, int>)
            Export(library, OperateAbi.StageWordsEntrypoint);
        StageWords = Words(words);
        words = (delegate* unmanaged[Cdecl]<XmipStr*, nuint, nuint*, int>)
            Export(library, OperateAbi.RoleWordsEntrypoint);
        RoleWords = Words(words);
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
    /// section 18's, section 19's request and section 27's symbols, each of which a runtime
    /// must export, its remote build too. Sections 10 to 16, section 17's
    /// serve side, section 19's signing and sections 25 and 26 are a node's, bound
    /// where the library exports them (<see cref="RemoteBuild"/>).</summary>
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

    /// <summary>Load the runtime's library and bind section 7. Null, with the
    /// reason, when there is none, it does not load, or it lacks one of
    /// <see cref="Entrypoints"/>.</summary>
    public static RuntimeRules? Load(string path, out string reason)
    {
        if (!NativeRuntime.TryLoad(path, out nint library, out reason))
        {
            return null;
        }

        foreach (string entrypoint in Entrypoints)
        {
            if (!NativeLibrary.TryGetExport(library, entrypoint, out _))
            {
                NativeRuntime.Free(library);
                reason = $"{path} does not export {entrypoint}";
                return null;
            }
        }

        return new RuntimeRules(library, path);
    }

    private static string[] Read(XmipStr* words, nuint count)
    {
        string[] read = new string[checked((int)count)];

        for (int at = 0; at < read.Length; at++)
        {
            unsafe
            {
                read[at] = words[at].Read();
            }
        }

        return read;
    }

    // A refusal longer than the buffer is cut at it: every refusal names a few
    // words and the stage words, far short of it.
    private static string Sentence(byte* said, nuint length)
    {
        unsafe
        {
            return Encoding.UTF8.GetString(said, (int)Math.Min(length, Small));
        }
    }

    private static nint Export(nint library, string entrypoint)
    {
        return NativeLibrary.GetExport(library, entrypoint);
    }

    // A node's binding, where the library exports all of it; a remote build
    // leaves it out, and its property refuses in words (RemoteBuild).
    private static T? Node<T>(nint library, IReadOnlyList<string> entrypoints, Func<T> bind)
        where T : class
    {
        return RemoteBuild.Carries(library, entrypoints) ? bind() : null;
    }

    // Any other status is a runtime breaking section 7's promise, not an answer.
    private static void Check(int status)
    {
        if (status != 0)
        {
            throw new InvalidOperationException(
                $"the runtime answered a section 7 rule with {(XmipStatus)status}");
        }
    }
}
