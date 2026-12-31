using System.Diagnostics.CodeAnalysis;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// A surface whose acts are taken only by a proven caller whose role may act
/// (ADR-0009, amendments 2026-10-03 and 2026-10-06): the one role check every
/// act passes from a browser or the desktop, over the runtime's gate
/// (<c>xmip_act_admitted_v1</c>) a node's operate listener asks too. It reads
/// as <paramref name="inner"/> reads; each act — pause and resume a scope,
/// and every action of an object's type on each object (ADR-0052, amendment
/// 2026-12-09): a Message's Replay, a Journey's Resume and Dismiss, a
/// Subscription's Pause and Resume, an Event subscription's Pause, Resume
/// and Remove — is refused in words, and nothing
/// reaches <paramref name="inner"/>, unless <paramref name="context"/>'s caller was
/// proven and the role <see cref="RoleAssignment"/> granted them may operate.
/// Every act, taken or refused, is audited as that caller (ADR-0062).
/// </summary>
/// <remarks>
/// The <c>who</c> a caller passes to an act is not read: the act is
/// <paramref name="context"/>'s, a caller the runtime proved and holds,
/// carried to the gate as its handle and never as a name: on a web host
/// what the runtime's authentication gate answered for the client
/// certificate (<c>xmip_caller_proven_v1</c>; ADR-0009, amendment
/// 2026-11-01), wherever the connection came from; the desktop's, the
/// account the runtime read from the operating system
/// (<c>xmip_caller_process_v1</c>). Where nothing was proven, or the handle
/// was released, every act is refused rather than taken on the caller's
/// word.
/// The <c>caller</c> an act names is not read either: an act the gate
/// admitted is handed on for the gate's own caller, so through a listener
/// the node decides again by that caller's own role (ADR-0009, the second
/// amendment of 2026-11-01).
/// </remarks>
/// <param name="inner">The surface read and acted through.</param>
/// <param name="context">Who asks and the role they hold
/// (<see cref="RoleAssignment.For"/>).</param>
/// <param name="audit">Where every act, taken or refused, is recorded.</param>
public sealed class GatedOperator(
    IOperatorSurface inner, RoleContext context, ProgramAudit audit) : IOperatorSurface
{
    /// <summary>The audit action every act through the gate records.</summary>
    public const string AuditAction = "act";

    /// <inheritdoc />
    public string Source => inner.Source;

    /// <inheritdoc />
    public bool IsAvailable => inner.IsAvailable;

    /// <inheritdoc />
    public string Declines => inner.Declines;

    /// <inheritdoc />
    public string Elsewhere => inner.Elsewhere;

    /// <inheritdoc />
    public IReadOnlyList<HealthRecord> Health(string scope)
    {
        return inner.Health(scope);
    }

    /// <inheritdoc />
    public MeasurementRecord? Measure(string scope, Counted counted)
    {
        return inner.Measure(scope, counted);
    }

    /// <inheritdoc />
    public Figures Figures(string scope)
    {
        return inner.Figures(scope);
    }

    /// <inheritdoc />
    public PressureFigures Pressure(string scope)
    {
        return inner.Pressure(scope);
    }

    /// <inheritdoc />
    public string Root()
    {
        return inner.Root();
    }

    /// <inheritdoc />
    public Figures Stage(string stage)
    {
        return inner.Stage(stage);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Locations(string stage)
    {
        return inner.Locations(stage);
    }

    /// <inheritdoc />
    public Figures MessagePath()
    {
        return inner.MessagePath();
    }

    /// <inheritdoc />
    public ScopeIndex Index()
    {
        return inner.Index();
    }

    /// <inheritdoc />
    public ScopeItem Describe(string scope)
    {
        return inner.Describe(scope);
    }

    /// <inheritdoc />
    public IReadOnlyList<ScopeItem> Children(string scope)
    {
        return inner.Children(scope);
    }

    /// <inheritdoc />
    public TopologySnapshot Topology()
    {
        return inner.Topology();
    }

    /// <inheritdoc />
    public IReadOnlyList<string> NodeScopes()
    {
        return inner.NodeScopes();
    }

    /// <inheritdoc />
    public RunHeader Run()
    {
        return inner.Run();
    }

    /// <inheritdoc />
    public PublishedNaming Naming()
    {
        return inner.Naming();
    }

    /// <inheritdoc />
    public string Published()
    {
        return inner.Published();
    }

    /// <inheritdoc />
    public NodeCapability Capability(string node)
    {
        return inner.Capability(node);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<SurfaceChange> WatchAsync(CancellationToken stop = default)
    {
        return inner.WatchAsync(stop);
    }

    /// <inheritdoc />
    public EventSubscriptionList EventSubscriptions()
    {
        return inner.EventSubscriptions();
    }

    /// <inheritdoc />
    public SubscriptionList Subscriptions()
    {
        return inner.Subscriptions();
    }

    /// <inheritdoc />
    public XmipDeadMessageList DeadMessages()
    {
        return inner.DeadMessages();
    }

    /// <inheritdoc />
    public WorkProcessInstanceList WorkProcessInstances()
    {
        return inner.WorkProcessInstances();
    }

    /// <inheritdoc />
    public XmipFailedMessageList FailedMessages(string scope, ulong from = 0, uint most = 0)
    {
        return inner.FailedMessages(scope, from, most);
    }

    /// <inheritdoc />
    /// <remarks>Only a role that may operate acts; every role sees the
    /// actions. Each object passes the runtime's gate and is audited on its
    /// own, taken or refused; those admitted are handed on in one call, each
    /// node asked once, and the node that owns each decides again.</remarks>
    public IReadOnlyList<ObjectActed> Act(
        uint action, IReadOnlyList<IActionable> objects, string who, HeldCaller? caller)
    {
        ArgumentNullException.ThrowIfNull(objects);

        (ObjectType Type, ActionDeclared Action)? declared =
            RuntimeLibrary.Rules.Actions.Declared(action);
        string type = declared?.Type.Name ?? string.Empty;
        string name = declared?.Action.Name ?? string.Empty;
        string word = declared?.Action.Word ?? string.Empty;
        // Every place is filled: refused here, or by the inner surface's
        // answer at the place the object was admitted from.
        ObjectActed[] answered = new ObjectActed[objects.Count];
        List<IActionable> admitted = [];
        List<int> places = [];
        string proven = string.Empty;

        for (int at = 0; at < objects.Count; at++)
        {
            IActionable one = objects[at];
            string target = $"{type} '{one.Target}' on {one.Node}";

            if (Admits(word, target, out proven, out string refused))
            {
                admitted.Add(one);
                places.Add(at);
            }
            else
            {
                answered[at] = new ObjectActed(
                    one.Node, one.Target, type, name, Acted.Refused, refused);
            }
        }

        if (admitted.Count > 0)
        {
            IReadOnlyList<ObjectActed> taken = inner.Act(action, admitted, proven, Holding);

            for (int at = 0; at < places.Count; at++)
            {
                answered[places[at]] = taken[at];
            }
        }

        return answered;
    }

    /// <inheritdoc />
    public bool TrySecrets(
        string node,
        HeldCaller? caller,
        [NotNullWhen(true)] out IReadOnlyList<SecretRecord>? secrets,
        [NotNullWhen(false)] out string? refusal)
    {
        if (!Admits("list secrets", node, out _, out string refused))
        {
            secrets = null;
            refusal = refused;
            return false;
        }

        return inner.TrySecrets(node, Holding, out secrets, out refusal);
    }

    /// <inheritdoc />
    public bool TryAudit(
        AuditQuery query, HeldCaller? caller,
        [NotNullWhen(true)] out AuditRead? read,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(query);

        string scope = query.Location ?? query.Pattern ?? "cluster";

        if (!Admits("read audit", scope, out _, out string refused))
        {
            read = null;
            refusal = refused;
            return false;
        }

        return inner.TryAudit(query, Holding, out read, out refusal);
    }

    /// <inheritdoc />
    public SecretOperation SetSecret(
        string node,
        string name,
        string kind,
        ReadOnlySpan<byte> utf8,
        string who,
        HeldCaller? caller)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(name);

        string target = $"the secret '{name}' at {(node.Length == 0 ? "the node" : node)}";

        // The bytes pass on as they came, never copied; the caller wipes them.
        return Admits(SecretOperation.Act, target, out string proven, out string refused)
            ? inner.SetSecret(node, name, kind, utf8, proven, Holding)
            : SecretOperation.Declined(node, name, refused);
    }

    /// <inheritdoc />
    public string PauseScope(string scope, string who, HeldCaller? caller)
    {
        return Admits("pause", scope, out string proven, out string refused)
            ? inner.PauseScope(scope, proven, Holding)
            : refused;
    }

    /// <inheritdoc />
    public string ResumeScope(string scope, HeldCaller? caller)
    {
        return Admits("resume", scope, out _, out string refused)
            ? inner.ResumeScope(scope, Holding)
            : refused;
    }

    /// <inheritdoc />
    public ScopeOperation Control(
        string scope, ScopeAction action, string who, HeldCaller? caller)
    {
        string word = action == ScopeAction.Pause ? "pause" : "resume";

        return Admits(word, scope, out string proven, out string refused)
            ? inner.Control(scope, action, proven, Holding)
            : new ScopeOperation(scope, action, false, refused);
    }

    // Whom an act the gate admitted is for: the gate's own caller, never one
    // an act names, handed to the inner surface, so through a listener the
    // node decides again by that caller's own role (ADR-0009, amendment
    // 2026-11-01).
    private HeldCaller? Holding => context.Caller;

    // The one check, the runtime's (xmip_act_admitted_v1): a caller the
    // runtime holds, by its handle, and a role that may act. Audited either
    // way, with who — the runtime's name for the caller — what, on what and
    // the role it was judged by.
    private bool Admits(string act, string target, out string proven, out string refused)
    {
        ArgumentNullException.ThrowIfNull(context);

        string? who = context.Who;
        Role role = context.At(ClusterSurfaces.NameOf(inner));
        proven = who ?? string.Empty;

        // The gate is the runtime's, once: a node's operate listener asks it
        // of every act that reaches it from another machine (ADR-0014,
        // amendment 2026-10-12).
        string? said = $"REFUSED. {who} may not {act} {target}: no role on this cluster";
        bool admitted = (role != Role.None || context.Caller is null)
            && RuntimeLibrary.Rules.SecurityRoles.Admitted(
                context.Caller, (int)(role == Role.None ? Role.Observer : role),
                act, target, out said);
        refused = said ?? string.Empty;

        audit.Record(
            AuditAction,
            admitted ? AuditPhase.Execute : AuditPhase.Failure,
            admitted ? AuditSeverity.Information : AuditSeverity.Warning,
            admitted ? $"{who} asked to {act} {target}" : refused,
            new Dictionary<string, string>
            {
                ["act"] = act,
                ["target"] = target,
                ["who"] = who ?? string.Empty,
                ["role"] = role.ToString(),
            });

        return admitted;
    }
}
