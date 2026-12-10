using System.Collections.Concurrent;
using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// Whom an act is for crosses as a parameter, never as ambient state
/// (ADR-0009, the second amendment of 2026-11-01): two callers acting at
/// once through the gate, each hopping threads between acts, each reach the
/// surface behind it as their own caller and no other, whatever caller an
/// act names.
/// </summary>
public sealed class GatedCallerTest : IDisposable
{
    private readonly TestFolder scratch = new("gated");

    public void Dispose()
    {
        scratch.Dispose();
    }

    [Fact]
    public async Task TwoCallersActingAtOnceEachReachTheSurfaceBehindTheGateAsTheirOwn()
    {
        Recording inner = new();
        ProgramAudit audit = new("Xmip.Surface.Test", scratch.Path);
        using RoleContext first = new(Role.Operator, RoleAssignment.ProcessCaller());
        using RoleContext second = new(Role.Operator, RoleAssignment.ProcessCaller());
        ulong firstHandle = first.Caller?.Handle ?? 0;
        ulong secondHandle = second.Caller?.Handle ?? 0;
        Assert.NotEqual(firstHandle, secondHandle);

        CancellationToken cancelled = TestContext.Current.CancellationToken;
        await Task.WhenAll(
            Task.Run(() => Acting(inner, first, audit, "first", second.Caller), cancelled),
            Task.Run(() => Acting(inner, second, audit, "second", first.Caller), cancelled));

        Assert.Equal(200, inner.Acts.Count);
        Assert.All(inner.Acts, act => Assert.Equal(
            act.Journey == "first" ? firstHandle : secondHandle, act.Caller));
    }

    // A hundred acts through the gate, each after a hop to another thread,
    // each naming the other caller, which the gate never reads.
    private static async Task Acting(
        Recording inner, RoleContext context, ProgramAudit audit, string journey,
        HeldCaller? named)
    {
        GatedOperator gated = new(inner, context, audit);
        uint resume = RuntimeLibrary.Rules.Actions.Named(ObjectTypeNumber.Journey, "resume")!.Id;
        IActionable failed = new ScopeObject(
            ObjectTypeNumber.Journey, "scope", journey, ObjectState.Failed);

        for (int each = 0; each < 100; each++)
        {
            await Task.Yield();
            ObjectActed done = Assert.Single(gated.Act(resume, [failed], "claimed", named));
            Assert.True(done.Applied, done.Said);
        }
    }

    // A surface that takes every act and keeps whom each was for.
    private sealed class Recording : IOperatorSurface
    {
        public ConcurrentBag<(string Journey, ulong Caller)> Acts { get; } = [];

        public string Source => "recording";

        public IReadOnlyList<HealthRecord> Health(string scope)
        {
            return [];
        }

        public MeasurementRecord? Measure(string scope, Counted counted)
        {
            return null;
        }

        public IReadOnlyList<ObjectActed> Act(
            uint action, IReadOnlyList<IActionable> objects, string who, HeldCaller? caller)
        {
            return [.. objects.Select(one =>
            {
                Acts.Add((one.Target, caller?.Handle ?? 0));
                return new ObjectActed(
                    one.Node, one.Target, "Journey", "Resume", ActOutcome.Taken, "taken");
            })];
        }

        public string PauseScope(string scope, string who, HeldCaller? caller)
        {
            return string.Empty;
        }

        public string ResumeScope(string scope, HeldCaller? caller)
        {
            return string.Empty;
        }
    }
}
