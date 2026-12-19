using System.Runtime.CompilerServices;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// What every screen, command and cmdlet reads. Two kinds of
/// implementation: <see cref="ListenerOperator"/> follows a node over gRPC
/// at its operate listener — <see cref="LocalOperator"/> on this machine,
/// <see cref="RemoteOperator"/> on another (ADR-0014, amendment 2026-10-13)
/// — and <see cref="SnapshotOperator"/> reads a snapshot a node published.
/// The records themselves — <see cref="HealthRecord"/>, <see cref="MeasurementRecord"/>,
/// <see cref="HealthState"/>, <see cref="Counted"/> — are the Operate model's
/// and the binding's, so a screen and a cmdlet read the same shape.
/// </summary>
/// <remarks>
/// ADR-0027: a surface reads snapshots the runtime published and never asks
/// the hot path. Nothing here can make a node wait. ADR-0052: there is no
/// surface that invents records; a surface that cannot reach anything says
/// so in <see cref="Source"/> and reports nothing.
/// <para>Every act takes <c>caller</c>: the caller the host's runtime proved
/// and holds whom the act is for — a browser's, which
/// <see cref="GatedOperator"/> admitted — handed through to the node, which
/// decides again by that caller's own role (ADR-0009, the second amendment of
/// 2026-11-01); null for this side itself, as the command line and the
/// PowerShell module act. <c>who</c> is the name an act is recorded by where
/// no node decides.</para>
/// </remarks>
public partial interface IOperatorSurface
{
    /// <summary>Where the records come from, shown on screen so nobody
    /// mistakes a stale file for a node.</summary>
    public string Source { get; }

    /// <summary>Whether the current publication source can be reached.</summary>
    public bool IsAvailable => true;

    /// <summary>
    /// Where the cluster this surface reads runs, in words, where that is
    /// another machine — so what stays with it there, its audit, is not what
    /// this machine holds; empty where it runs on this one or is read from a
    /// file here. What a view reads to say whose audit it shows, never the
    /// surface's kind or name (ADR-0052, amendment 2026-12-09).
    /// </summary>
    public string Elsewhere => string.Empty;

    /// <summary>Health at and beneath a scope, worst first, most severe first
    /// within a mood.</summary>
    public IReadOnlyList<HealthRecord> Health(string scope);

    /// <summary>One kind of count, summed over the scope; a pressure kind
    /// rolled up as it reads — the longest time, the least room.</summary>
    public MeasurementRecord? Measure(string scope, Counted counted);

    /// <summary>The six figures at a scope, in the order every surface says them.</summary>
    public Figures Figures(string scope)
    {
        return Surface.Figures.Read(this, scope);
    }

    /// <summary>The pressure on what a node bounds at a scope, rolled up
    /// beneath it, said beside the six figures (ADR-0076 clause 5).</summary>
    public PressureFigures Pressure(string scope)
    {
        return PressureFigures.Read(this, scope);
    }

    /// <summary>
    /// The scope the publisher publishes at, where every drill starts: a
    /// System Tests roll's cluster, <c>xmip:///&lt;cluster&gt;</c>, where the publication
    /// says so; the root otherwise. Until 2026-09-26 every drill started at
    /// the root, above the cluster, so the first level of every surface was
    /// one row — the cluster — and <c>xmip list</c> with no scope listed
    /// that one row.
    /// </summary>
    public string Root()
    {
        return ScopeTree.Root;
    }

    /// <summary>
    /// The six figures on one stage of the message path, summed over every
    /// scope where that stage begins (<see cref="ScopeIndex.StageScopes"/>):
    /// what a Receive, Work Process or Send card counts. A count not on the stage —
    /// a scenario's, a backlog's — is no figure of it.
    /// </summary>
    public Figures Stage(string stage)
    {
        return Surface.Figures.Sum(stage, Index().StageScopes(stage).Select(Figures));
    }

    /// <summary>
    /// What is configured at a stage across the cluster — each Receive
    /// Location, Subscription or Send Port, one scope each and each name
    /// once, its first scope in ordinal order: every scope of the kind
    /// configured at the stage (<see cref="ScopeIndex.Configured"/>; ADR-0027,
    /// amendment 2026-12-09). Until 2026-09-26 a stage card called every leaf
    /// beneath its stage, each contract and identity step, a thing
    /// configured; until 2026-11-11 a Subscription every node holds was
    /// counted once per node (ADR-0052, amendment 2026-11-11).
    /// </summary>
    public IReadOnlyList<string> Locations(string stage)
    {
        return
        [
            .. Index().Configured(stage)
                .DistinctBy(scope => ScopeTree.Parts(scope)[^1], StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// The message path's figures, as the prompt's letters and the Monitor's
    /// cards say them: the Streams received at Receive, the Journeys through
    /// Process and the Messages and Bytes out at Send — each from its own
    /// stage — and what is retrying or has failed anywhere at or beneath
    /// <see cref="Root"/>.
    /// </summary>
    public Figures MessagePath()
    {
        // Each stage gives the figure it counts (observe::Counted::at, asked of
        // the runtime), so no stage word is written here.
        Dictionary<Counted, Figures> counting = ScopeTree.Stages.ToDictionary(
            ScopeTree.CountedAt, Stage);
        Figures stages = Surface.Figures.Sum(Root(), counting.Values);
        Figures all = Figures(Root());

        ulong? Counting(Counted counted, Func<Figures, ulong?> figure)
        {
            return counting.TryGetValue(counted, out Figures? at) ? figure(at) : null;
        }

        return new Figures(
            Root(),
            Counting(Counted.Streams, at => at.Streams),
            Counting(Counted.Messages, at => at.Messages),
            Counting(Counted.Journeys, at => at.Journeys),
            stages.Bytes,
            all.Retrying,
            all.Failed,
            all.Observed);
    }

    /// <summary>
    /// The publication as the scope tree it is, built once and answered from
    /// by lookup (ADR-0052, amendment 2026-09-15: the index). A surface that
    /// keeps one per publication returns it; this default builds one from
    /// everything beneath the root.
    /// </summary>
    public ScopeIndex Index()
    {
        return ScopeIndex.Build(Health(ScopeTree.Root), [], 0, Source);
    }

    /// <summary>One scope as a row of the tree.</summary>
    public ScopeItem Describe(string scope)
    {
        return ScopeItem.Read(this, scope);
    }

    /// <summary>The direct children beneath a scope, one row each.</summary>
    public IReadOnlyList<ScopeItem> Children(string scope)
    {
        return ScopeItem.Children(this, scope);
    }

    /// <summary>
    /// The configured and observed communication topology. A surface that
    /// cannot publish topology returns an empty snapshot and names why in its
    /// source; it never infers application meaning from network traffic.
    /// </summary>
    public TopologySnapshot Topology()
    {
        return TopologySnapshot.Empty($"{Source} — topology is not published by this surface");
    }

    /// <summary>
    /// The scopes of the nodes this surface reads, in ordinal order: each thing
    /// the publisher's topology draws as a node (<c>observe::topology</c>'s node
    /// kind), where a topology is published; with none to say, each scope
    /// directly beneath the root, which is where a node's own publication puts
    /// itself. Until 2026-09-25 the Monitor counted the scopes beneath the root
    /// alone, and a System Tests cluster — its nodes beneath
    /// <c>xmip:///&lt;cluster&gt;/node</c> — came out as one node, the cluster
    /// (ADR-0052, amendment 2026-09-25).
    /// </summary>
    public IReadOnlyList<string> NodeScopes()
    {
        string[] drawn =
        [
            .. Topology().Nodes
                .Where(node => node.Kind == TopologyNodeKind.Node)
                .Select(node => node.Scope)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        return drawn.Length > 0
            ? drawn
            : [.. Index().Nodes().Select(node => ScopeTree.Root + node)];
    }

    /// <summary>
    /// What the run behind this surface was started with — the tests, the
    /// nodes, their roles and Node capabilities, how hard — when its publisher says;
    /// <see cref="RunHeader.None"/> when it does not, which every surface
    /// but a System Tests snapshot answers today.
    /// </summary>
    public RunHeader Run()
    {
        return RunHeader.None;
    }

    /// <summary>
    /// How the cluster behind this surface is named for a person, where its
    /// publisher says: the short name the cluster's file declares and that
    /// file (ADR-0028, amendment 2026-11-28). <see cref="PublishedNaming.None"/>
    /// where it says nothing. What a face shows of it is <see cref="ClusterNamed"/>.
    /// </summary>
    public PublishedNaming Naming()
    {
        return PublishedNaming.None;
    }

    /// <summary>
    /// The publication this surface answers from now as TOML, as its
    /// publisher writes it — a node's own or its cluster's gathered one — what
    /// a Report is opened with (<see cref="ReportProbe.Publication"/>): asked
    /// when one is opened, never on a tick. Empty where nothing was published
    /// or this surface holds no publication.
    /// </summary>
    public string Published()
    {
        return string.Empty;
    }

    /// <summary>
    /// What one node declares (ADR-0056) — its roles and its Node
    /// capabilities — by name. What the node
    /// itself published wins; a node the publication holds no capability
    /// record for falls back to what <c>[run]</c> says it was started with,
    /// and <see cref="NodeCapability.Published"/> says which of the two a
    /// surface is showing. A face that already holds an index asks the index;
    /// none of them parses the published file itself (ADR-0014, amendment
    /// 2026-09-19).
    /// </summary>
    public NodeCapability Capability(string node)
    {
        NodeCapability published = Index().Capability(node);

        return published.Said ? published : Run().Capability(node);
    }

    /// <summary>
    /// Changes to the snapshots this surface reads. The first item announces
    /// the current view; later items arrive when its publisher advances.
    /// Implementations may coalesce changes because snapshots, not events, are
    /// the source of truth.
    /// </summary>
    public async IAsyncEnumerable<SurfaceChange> WatchAsync(
        [EnumeratorCancellation] CancellationToken stop = default)
    {
        yield return SurfaceChange.Initial(Source);

        // Cancellation is the normal end of a watch: awaited without a throw.
        await Task.Delay(Timeout.InfiniteTimeSpan, stop)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <summary>Complete readings for a renderer: listeners prepare the next
    /// publication off its thread before announcing it. Other surfaces already
    /// hold their reading when their watch announces a change.</summary>
    public IAsyncEnumerable<SurfaceChange> WatchReadingsAsync(CancellationToken stop = default)
    {
        return WatchAsync(stop);
    }

    /// <summary>Pause everything at and beneath a scope, by <paramref name="who"/>.
    /// The first operation that acts rather than reads. Returns what the runtime
    /// said, for the operator to see.</summary>
    public string PauseScope(string scope, string who, HeldCaller? caller);

    /// <summary>Resume everything at and beneath a scope.</summary>
    public string ResumeScope(string scope, HeldCaller? caller);

    /// <summary>
    /// Apply one <see cref="ScopeAction"/> and say what came of it. The
    /// default takes the surface at its word; a surface that knows whether
    /// the runtime applied the act overrides this and says so.
    /// </summary>
    public ScopeOperation Control(
        string scope, ScopeAction action, string who, HeldCaller? caller)
    {
        string said = action == ScopeAction.Pause
            ? PauseScope(scope, who, caller)
            : ResumeScope(scope, caller);

        return new ScopeOperation(scope, action, true, said);
    }
}
