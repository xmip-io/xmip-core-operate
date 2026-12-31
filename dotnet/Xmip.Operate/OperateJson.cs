using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Xmip.Operate;

/// <summary>
/// The JSON the runtime writes, read by source-generated code: snake_case,
/// every constructor parameter required, and no reflection, so a phone's
/// trimmed, ahead-of-time build reads it as a desktop does. Each wire record
/// is the shape one section writes, turned into the record .NET keeps by
/// the list it belongs to.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(SubscriptionsWire))]
[JsonSerializable(typeof(EventSubscriptionsWire))]
[JsonSerializable(typeof(XmipDeadMessagesWire))]
[JsonSerializable(typeof(XmipFailedMessagesWire))]
[JsonSerializable(typeof(InstancesWire))]
[JsonSerializable(typeof(ProcessMonitor))]
[JsonSerializable(typeof(FromToWire))]
[JsonSerializable(typeof(ProcessesWire))]
[JsonSerializable(typeof(UnheardListWire))]
[JsonSerializable(typeof(BatchUnheardWire))]
[JsonSerializable(typeof(DatabaseUpgradeWire))]
[JsonSerializable(typeof(ModuleProbedWire))]
[JsonSerializable(typeof(ActAskedWire[]))]
[JsonSerializable(typeof(ActResultsWire))]
[JsonSerializable(typeof(RequestWrittenWire))]
[JsonSerializable(typeof(NodeIssuedWire))]
[JsonSerializable(typeof(HostIssuedWire))]
[JsonSerializable(typeof(SurfaceHeadWire))]
[JsonSerializable(typeof(StandingWire))]
[JsonSerializable(typeof(SurfaceActAskedWire))]
[JsonSerializable(typeof(SurfaceActedWire))]
[JsonSerializable(typeof(ControlAskedWire))]
[JsonSerializable(typeof(ControlledWire))]
[JsonSerializable(typeof(FailedAskedWire))]
[JsonSerializable(typeof(SecretAskedWire))]
[JsonSerializable(typeof(SecretSetWire))]
[JsonSerializable(typeof(DrawingWire))]
[JsonSerializable(typeof(DrawnLinesWire))]
[JsonSerializable(typeof(DebuggerAskedWire))]
[JsonSerializable(typeof(DebuggerWire))]
[JsonSerializable(typeof(BreakpointAsked))]
[JsonSerializable(typeof(BreakpointSetWire))]
[JsonSerializable(typeof(XmipJourneyAskedWire))]
[JsonSerializable(typeof(OpenedWire))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(string[][]))]
internal sealed partial class OperateJson : JsonSerializerContext
{
    /// <summary>The value <paramref name="json"/> is; a JSON null is no
    /// list the runtime writes.</summary>
    internal static T Read<T>(ReadOnlySpan<byte> json, JsonTypeInfo<T> type)
    {
        return JsonSerializer.Deserialize(json, type)
            ?? throw new JsonException($"the runtime wrote null for {typeof(T).Name}");
    }

    /// <summary>As the reader of UTF-8, of a sentence a call that acts said
    /// (<see cref="NativeOnce"/>).</summary>
    internal static T Read<T>(string json, JsonTypeInfo<T> type)
    {
        return JsonSerializer.Deserialize(json, type)
            ?? throw new JsonException($"the runtime wrote null for {typeof(T).Name}");
    }

    /// <summary>Text the runtime wrote, empty where it wrote none.</summary>
    internal static string Text(string? text)
    {
        return text ?? string.Empty;
    }

    /// <summary>An array of [name, value] pairs, in the order written: the
    /// one reader of the pairs sections 15 and 29 write.</summary>
    internal static KeyValuePair<string, string>[] Pairs(
        IReadOnlyList<IReadOnlyList<string?>> pairs)
    {
        return [.. pairs.Select(pair => new KeyValuePair<string, string>(
            Text(pair[0]), Text(pair[1])))];
    }
}

// Section 14 and a publication's Subscriptions.
internal sealed record SubscriptionsWire(IReadOnlyList<SubscriptionWire> Subscriptions);

internal sealed record SubscriptionWire(
    string? Node,
    string? Name,
    string? Application,
    string? Filter,
    string? Destination,
    string? File,
    string? Configuration,
    string? State,
    bool Paused,
    string? By,
    ulong PickedUp,
    ulong Held,
    long SinceUnixNanos,
    IReadOnlyList<string?>? SendPorts = null);

// Section 11's subscriptions on a hub, and who went unheard.
internal sealed record EventSubscriptionsWire(
    IReadOnlyList<EventSubscriptionWire> EventSubscriptions,
    IReadOnlyList<UnheardWire> Unheard);

internal sealed record EventSubscriptionWire(
    string? Node,
    ulong Id,
    string? Subscriber,
    string? Party,
    string? Action,
    string? Scope,
    string? State,
    bool Paused,
    ulong Queued,
    ulong Capacity,
    ulong Delivered,
    ulong Missed,
    long SinceUnixNanos);

internal sealed record UnheardWire(
    string? By, string? Node, long SinceUnixNanos, string? Why, string? Said);

// Section 15's Dead Message Queues.
internal sealed record XmipDeadMessagesWire(IReadOnlyList<XmipDeadMessageWire> DeadMessages);

internal sealed record XmipDeadMessageWire(
    string? Node,
    string? Message,
    ulong Sequence,
    string? Location,
    long ReceivedUnixNanos,
    IReadOnlyList<IReadOnlyList<string?>> Validation,
    IReadOnlyList<IReadOnlyList<string?>> Promoted,
    IReadOnlyList<IReadOnlyList<string?>> Declines);

// Section 16's Messages that failed, by Send Port; a surface's list (section
// 28.2) says too whether it is one, and why not.
internal sealed record XmipFailedMessagesWire(
    IReadOnlyList<FailedPortWire> FailedMessages, bool Listed = true, string? Failure = null);

internal sealed record FailedPortWire(
    string? Node,
    string? SendPort,
    ulong Count,
    ulong? Next,
    IReadOnlyList<FailedWire> Messages,
    bool Blocked);

internal sealed record FailedWire(string? Journey, ulong Sequence, string? Reason);

// Section 29's Instances, by Definition: a Work Process, a Receive Location
// or a Send Location.
internal sealed record InstancesWire(
    IReadOnlyList<WorkProcessWire> WorkProcessInstances, ProcessMonitor? Lifecycle = null,
    IReadOnlyList<ProcessPopulationRecord>? ProcessPopulations = null);

internal sealed record WorkProcessWire(
    string? Node,
    string? Kind,
    string? KindName,
    string? WorkProcess,
    string? Port,
    string? Uri,
    IReadOnlyList<UriStepWire> UriSteps,
    ulong FailedCount,
    IReadOnlyList<FailedWire> Failed,
    IReadOnlyList<InstanceWire> Instances,
    JsonElement? Lifecycle = null);

internal sealed record UriStepWire(string? Kind, string? Shown, string? Uri, string? Title);

internal sealed record InstanceWire(
    string? Instance,
    string? Uri,
    IReadOnlyList<UriStepWire> UriSteps,
    string? State,
    string? WaitsFor,
    long? UntilUnixNanos,
    IReadOnlyList<IReadOnlyList<string?>> Correlations,
    string? Code,
    string? Reason,
    string? FailedBy,
    IReadOnlyList<IReadOnlyList<string?>> Values,
    IReadOnlyList<HandledWire> History,
    ulong Earlier,
    IReadOnlyList<InstanceHopWire> Path,
    string? PathShown,
    string? PathTitle,
    long UpdatedUnixNanos,
    long StartedUnixNanos,
    long? StoppedUnixNanos,
    ulong DurationNanos,
    string? Duration,
    long? ExpectedCompletionUnixNanos = null);

internal sealed record HandledWire(
    long AtUnixNanos, string? What, string? Message, string? Journey);

internal sealed record InstanceHopWire(
    string? Step,
    string? Node,
    string? Definition,
    string? Port,
    string? Message,
    string? Journey,
    long AtUnixNanos,
    string? Said,
    string? Uri);

// Section 8's from and to of one scope.
internal sealed record FromToWire(
    string? From,
    string? To,
    IReadOnlyList<HopWire> Hops,
    string? Unrouted,
    string? Line,
    string? Path,
    bool Beneath);

internal sealed record HopWire(string? Kind, string? Name, string? Node, string? Transport);

// Section 13's declarations standing in a directory.
internal sealed record ProcessesWire(string? Directory, IReadOnlyList<ProcessWire> Processes);

internal sealed record ProcessWire(
    string? File,
    string? Name,
    string? Location,
    string? Purpose,
    int Pid,
    long StartedUnix,
    string? Path,
    IReadOnlyDictionary<string, string?> Said);

// Section 11's members not heard, by the hub or by a drained batch.
internal sealed record UnheardListWire(IReadOnlyList<UnheardWire> Unheard);

internal sealed record BatchUnheardWire(IReadOnlyList<UnheardWire> Unheard, bool Changed);

// Section 20's scripts of one upgrade.
internal sealed record DatabaseUpgradeWire(uint Version, IReadOnlyList<DatabaseScriptWire> Scripts);

internal sealed record DatabaseScriptWire(string? Name, string? Text);

// Section 26's probe of one module library.
internal sealed record ModuleProbedWire(
    string? Library,
    int Status,
    string? Provider,
    string? Module,
    string? Standard,
    uint AbiVersion,
    string? TraitVersion,
    string? ModuleVersion,
    string? LastError,
    string? Unloadable,
    string? Refusal,
    bool Conforms,
    IReadOnlyList<string?> Log);

// Section 17's act on a remote node: each object asked, and what came of it.
internal sealed record ActAskedWire(string Target, string Expected);

internal sealed record ActResultsWire(IReadOnlyList<ActResultWire> Results);

internal sealed record ActResultWire(string? Target, int Status, string? Said);

// Section 19's request: the paths of the key and the request written.
internal sealed record RequestWrittenWire(string? Key, string? Request);

// Section 22's node issued: the paths of the files written.
internal sealed record NodeIssuedWire(string? Certificate, string? Key, string? Anchors);

// Section 21's host issued: the paths of the files written.
internal sealed record HostIssuedWire(string? Certificate, string? Key, string? Anchor);

// Section 28.2's surface: the head of a changed reading, how it stands, and
// what it is asked and answers.
internal sealed record SurfaceHeadWire(
    ulong Reading, bool Changed, ulong Revision, string? Root, string? Said);

internal sealed record StandingWire(
    bool Connected, string? Reason, bool Gathers, string? Declines);

internal sealed record SurfaceActAskedWire(uint Action, IReadOnlyList<SurfaceObjectWire> Objects);

internal sealed record SurfaceObjectWire(string Node, string Target, string Expected);

internal sealed record SurfaceActedWire(IReadOnlyList<SurfaceResultWire> Results);

internal sealed record SurfaceResultWire(string? Node, string? Target, int Outcome, string? Said);

internal sealed record ControlAskedWire(string Scope, string Action, string Who);

internal sealed record ControlledWire(bool Applied, int Outcome, string? Result);

internal sealed record FailedAskedWire(string Scope, ulong From, uint Most);

internal sealed record SecretAskedWire(string Node, string Name, string Kind);

internal sealed record SecretSetWire(bool Applied, int Outcome, string? Result);
