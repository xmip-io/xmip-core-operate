using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The surface over a node's operate listener, followed over gRPC (ADR-0014,
/// amendments 2026-10-12 and 2026-10-13; ADR-0052, amendment 2026-10-05),
/// which the command line, the PowerShell module and the GUIs all operate a
/// node through — <see cref="LocalOperator"/> on this machine, at the node's
/// local endpoint, and <see cref="RemoteOperator"/> on another, at its
/// operate address inside Xmip's mutual TLS. SignalR stays between a web
/// host and its browser.
/// </summary>
/// <remarks>
/// The surface is the runtime's, <c>operate::surface::listener</c>, opened
/// across the C ABI (<c>xmip_operate.h</c> section 28.2), the one the command
/// line reads in Rust (ADR-0052, amendment 2026-11-18). It follows what the
/// runtime calls answered: the cluster's view where the node it reaches
/// gathers one — a node declaring the monitoring role — and the node's own
/// publication where the node refuses, its answer deciding as each
/// connection to it is made, never by a name (the design approved
/// 2026-11-12, section 3.4). It reads what it follows once per revision and
/// is told, never asks, when it advances; a lost node is told too, every
/// answer empty until it is back — never the publication held from before —
/// and the runtime's follow tries it again on its own loop.
///
/// An act crosses without a name: the node takes it as the identity the
/// connection proved — this side's certificate, or on the local endpoint
/// the user this process runs as — admitted by the role the node grants
/// it, and refuses it in words otherwise (ADR-0009). The <c>who</c> an act
/// is given here does not leave this process; a <c>caller</c> does: the node
/// is handed it and decides by its own role (ADR-0009, amendment 2026-11-01).
/// </remarks>
public abstract partial class ListenerOperator : IOperatorSurface, IDisposable
{
    private readonly HeldSurface _held;

    /// <summary>A surface over the node the runtime opened as
    /// <paramref name="node"/>, called <paramref name="address"/> in what it
    /// says, of the <paramref name="kind"/> its <see cref="Source"/> opens
    /// with.</summary>
    private protected ListenerOperator(string kind, string address, SurfaceNode node)
    {
        Kind = kind;
        Address = address;
        _held = new HeldSurface(node, readsAhead: false, TimeProvider.System);
    }

    /// <summary>Where the node is, as <see cref="Source"/> opens: <c>LOCAL</c>
    /// on this machine, <c>REMOTE</c> on another.</summary>
    public string Kind { get; }

    /// <summary>Where the node is reached: its operate address, or its local
    /// endpoint.</summary>
    public string Address { get; }

    /// <summary>Whether the node answered when last asked or told.</summary>
    public bool IsConnected => _held.Node.Standing().Connected;

    /// <inheritdoc />
    public bool IsAvailable => IsConnected;

    /// <summary>Why the node does not answer, when it does not.</summary>
    public string Reason => _held.Node.Standing().Reason;

    /// <summary>Whether the node this reaches gathers its cluster's view, so
    /// that this follows that view and answers for the whole cluster: false
    /// until the node's answer decides, while it is lost, and where it
    /// gathers none.</summary>
    public bool Gathers => _held.Node.Standing().Gathers;

    /// <inheritdoc />
    /// <remarks>Where the node gathers its cluster's view, what that view says
    /// of itself follows — <c>&lt;cluster&gt;, gathered by &lt;node&gt;</c> and
    /// how many it reached, the runtime's words and never this one's.</remarks>
    public string Source => _held.Source;

    /// <inheritdoc />
    /// <remarks>Empty: an act is asked at the node's door, which decides,
    /// and is refused in words where the node is not reached.</remarks>
    public string Declines => _held.Declines;

    /// <inheritdoc />
    /// <remarks>Empty: a node at its local endpoint runs on this machine;
    /// <see cref="RemoteOperator"/> says where its node runs.</remarks>
    public virtual string Elsewhere => string.Empty;

    /// <summary>Ask the node for its publication: whether it answered, why
    /// not in <see cref="Reason"/>.</summary>
    public bool Connect()
    {
        return _held.Node.Answers();
    }

    /// <summary>Answer every question from one reading of what this follows,
    /// read again only where a follow tells of another: a surface opened for
    /// one answer, as a cmdlet's is, asks the node once and not once for
    /// each record it answers about.</summary>
    public void Hold()
    {
        _held.Hold();
    }

    /// <inheritdoc />
    public ScopeIndex Index()
    {
        return _held.Read().Index;
    }

    /// <inheritdoc />
    public IReadOnlyList<HealthRecord> Health(string scope)
    {
        return Index().Health(scope);
    }

    /// <inheritdoc />
    public Figures Figures(string scope)
    {
        return Index().Figures(scope);
    }

    /// <inheritdoc />
    public MeasurementRecord? Measure(string scope, Counted counted)
    {
        return Index().Measure(scope, counted);
    }

    /// <inheritdoc />
    public TopologySnapshot Topology()
    {
        return _held.Read().Topology;
    }

    /// <inheritdoc />
    public RunHeader Run()
    {
        return _held.Read().Run;
    }

    /// <inheritdoc />
    public PublishedNaming Naming()
    {
        return _held.Read().Naming;
    }

    /// <inheritdoc />
    public string Published()
    {
        return _held.Node.Published();
    }

    /// <inheritdoc />
    public string Root()
    {
        return _held.Read().Root;
    }

    /// <inheritdoc />
    public EventSubscriptionList EventSubscriptions()
    {
        return _held.Read().EventSubscriptions;
    }

    /// <inheritdoc />
    public SubscriptionList Subscriptions()
    {
        return _held.Read().Subscriptions;
    }

    /// <inheritdoc />
    public XmipDeadMessageList DeadMessages()
    {
        return _held.Read().DeadMessages;
    }

    /// <inheritdoc />
    public WorkProcessInstanceList WorkProcessInstances()
    {
        return _held.Read().WorkProcessInstances;
    }

    /// <inheritdoc />
    /// <remarks>What the node's publication carries: each Port's count and
    /// its window of the oldest, <paramref name="from"/> a place in the
    /// Port's queue and no next (<see cref="IOperatorSurface.FailedMessages"/>
    /// says why).</remarks>
    public XmipFailedMessageList FailedMessages(string scope, ulong from = 0, uint most = 0)
    {
        return _held.Failed(scope, from, most);
    }

    /// <inheritdoc />
    /// <remarks>Each node is asked once at its door with every object of its
    /// own, each carrying the state it was found in; the node that owns it
    /// decides.</remarks>
    public IReadOnlyList<ObjectActed> Act(
        uint action, IReadOnlyList<IActionable> objects, string who, HeldCaller? caller)
    {
        return _held.Act(caller, action, objects);
    }

    /// <inheritdoc />
    public string PauseScope(string scope, string who, HeldCaller? caller)
    {
        return Control(scope, ScopeAction.Pause, who, caller).Result;
    }

    /// <inheritdoc />
    public string ResumeScope(string scope, HeldCaller? caller)
    {
        return Control(scope, ScopeAction.Resume, string.Empty, caller).Result;
    }

    /// <inheritdoc />
    /// <remarks>Asked as <paramref name="caller"/> at the door of the node
    /// the scope is on, as a Subscription's pause is, and decided by that
    /// node (ADR-0014, amendment 2026-12-09).</remarks>
    public ScopeOperation Control(
        string scope, ScopeAction action, string who, HeldCaller? caller)
    {
        return _held.Control(caller, scope, action, who);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<SurfaceChange> WatchAsync(CancellationToken stop = default)
    {
        return _held.WatchAsync(stop);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<SurfaceChange> WatchReadingsAsync(CancellationToken stop = default)
    {
        return _held.WatchReadingsAsync(stop);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>End every watch, the follow and the node's handle.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _held.Dispose();
        }
    }
}
