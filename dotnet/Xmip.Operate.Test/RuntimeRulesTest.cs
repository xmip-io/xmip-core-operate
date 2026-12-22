using System.Text.Json;
using Xmip.Abi.Operate;
using Xmip.Surface;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeRules"/> crosses section 7 of <c>xmip_operate.h</c> to
/// the runtime this estate built (<see cref="Library"/>) and brings back what
/// the owning crate says. The rules themselves are tested once, in Rust,
/// where they are written (<c>observe</c>'s <c>scope.rs</c> and
/// <c>health.rs</c>, <c>node</c>'s <c>stage.rs</c>); these prove the
/// crossing: strings in and out, the fill shape, a refusal carried whole and
/// every mood.
/// </summary>
public sealed class RuntimeRulesTest
{
    private static readonly Lazy<RuntimeRules> s_loaded = new(() =>
    {
        Assert.True(
            File.Exists(Library),
            $"no runtime at {Library}: cargo build in module/core/operation/operate, "
                + $"then build this project, or set {RuntimeLibrary.EnvironmentVariable}");

        if (!RuntimeRules.TryLoad(Library, out RuntimeRules? rules, out string? reason))
        {
            throw new InvalidOperationException(reason);
        }

        // Being in this process admits a subscriber to nothing: the tests
        // hand the hub a policy, as a hosting program does, and a subscriber
        // still has to prove to be a Party.
        Bound(rules, rules.Events, RuntimeEvents.Entrypoints)
            .AuthorizeBy(RuntimeEventsTest.Allowed);
        return rules;
    });

    /// <summary>The runtime this estate built, where the one rule finds it
    /// (<see cref="RuntimeLibrary"/>): <c>XMIP_RUNTIME_LIBRARY</c> first, as
    /// the landing sets it, else the library the model's project copies beside
    /// this assembly. A process calls one runtime library
    /// (<see cref="NativeRuntime"/>), and the test cluster's reader finds it by
    /// the same rule, so every test here loads this one.</summary>
    internal static string Library { get; } = RuntimeLibrary.Choose(
        Environment.GetEnvironmentVariable(RuntimeLibrary.EnvironmentVariable),
        RuntimeLibrary.Beside);

    /// <summary>The runtime this estate built, loaded once for every test
    /// that crosses to it.</summary>
    internal static RuntimeRules Rules => s_loaded.Value;

    // A node's build carries every section; a test of one fails here, in the
    // runtime's words, where it does not.
    internal static RuntimeDesign Design => Bound(Rules, Rules.Design, RuntimeDesign.Entrypoints);

    internal static RuntimeEvents Events => Bound(Rules, Rules.Events, RuntimeEvents.Entrypoints);

    internal static RuntimeCatalogue Catalogue =>
        Bound(Rules, Rules.Catalogue, RuntimeCatalogue.Entrypoints);

    internal static RuntimeProcesses Processes =>
        Bound(Rules, Rules.Processes, RuntimeProcesses.Entrypoints);

    internal static RuntimeEventSubscriptions EventSubscriptions =>
        Bound(Rules, Rules.EventSubscriptions, RuntimeEventSubscriptions.Entrypoints);

    internal static RuntimeSubscriptions Subscriptions =>
        Bound(Rules, Rules.Subscriptions, RuntimeSubscriptions.Entrypoints);

    internal static RuntimeDeadMessages DeadMessages =>
        Bound(Rules, Rules.DeadMessages, RuntimeDeadMessages.Entrypoints);

    internal static RuntimeMessages Messages =>
        Bound(Rules, Rules.Messages, RuntimeMessages.Entrypoints);

    internal static RuntimeInstances Instances =>
        Bound(Rules, Rules.Instances, RuntimeInstances.Entrypoints);

    internal static RuntimeDatabases Databases =>
        Bound(Rules, Rules.Databases, RuntimeDatabases.Entrypoints);

    internal static RuntimeSecureSurface Hosting =>
        Bound(Rules, Rules.Hosting, RuntimeSecureSurface.Entrypoints);

    internal static RuntimeReports Reports =>
        Bound(Rules, Rules.Reports, RuntimeReports.Entrypoints);

    internal static RuntimeModules Modules =>
        Bound(Rules, Rules.Modules, RuntimeModules.Entrypoints);

    // A publication's text read, or the test ends with why.
    internal static Publication Published(string text)
    {
        return Rules.Publications.TryRead(text, out Publication? read, out string? refusal)
            ? read
            : throw new InvalidOperationException(refusal);
    }

    private static T Bound<T>(RuntimeRules rules, T? section, IReadOnlyList<string> entrypoints)
        where T : class
    {
        return section ?? throw new InvalidOperationException(rules.Refusal(entrypoints));
    }

    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The test cluster's nodes by what each declares; a name made from the
    // receiving node's that carries what is not ASCII across; and the
    // receiving node directly beneath the root and beneath its cluster.
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_processor = s_cluster.WithRole("work-processing");
    private static readonly string s_sender = s_cluster.WithRole("sending");
    private static readonly string s_wide = $"{s_receiver}ö";
    private static readonly string s_top = $"xmip:///{s_receiver}";
    private static readonly string s_node = $"{s_cluster.Scope}/node/{s_receiver}";

    /// <summary>A scope, a candidate, and whether the one holds the other.</summary>
    public static TheoryData<string, string, bool> Containment => new()
    {
        { s_top, $"{s_top}/ReceiveLocation/a", true },
        { s_top, $"{s_top}x", false },
        { "", s_top, true },
        { $"xmip://localhost/{s_receiver}", $"{s_top}/ReceiveLocation", true },
        { $"{s_top}/ReceiveLocation", s_top, false },
        { $"xmip:///{s_wide}/å", $"xmip:///{s_wide}/å/ä", true },
    };

    /// <summary>A candidate, a pattern, and whether the one matches the other.</summary>
    public static TheoryData<string, string, bool> Wildcards => new()
    {
        { s_node, $"{s_cluster.Name.ToLowerInvariant()}/NODE/{s_receiver[..1]}*", true },
        { s_node, $"{s_cluster.Scope}/node", false },
        { $"xmip:///{s_wide}/å", $"xmip:///{s_wide.ToUpperInvariant()}/?", true },
        { "", "*", true },
    };

    [Theory]
    [MemberData(nameof(Containment))]
    public void ContainmentCrossesBothWays(string scope, string candidate, bool contains)
    {
        Assert.Equal(contains, Rules.Contains(scope, candidate));
    }

    [Theory]
    [MemberData(nameof(Wildcards))]
    public void TheWildcardCrossesAsTheOneRule(string candidate, string pattern, bool matches)
    {
        Assert.Equal(matches, Rules.Matches(candidate, pattern));
    }

    [Fact]
    public void PartsComeBackAsTheSegmentsTopFirst()
    {
        Assert.Equal(
            [s_receiver, "ReceiveLocation", "orders"],
            Rules.Parts($"xmip://localhost:9000/{s_receiver}/ReceiveLocation/orders/"));
        Assert.Equal([s_wide, "å"], Rules.Parts($"xmip:///{s_wide}/å"));
        Assert.Empty(Rules.Parts("xmip:///"));

        string deep = "xmip:///" + string.Join('/', Enumerable.Range(0, 40));

        Assert.Equal(40, Rules.Parts(deep).Length);
    }

    [Fact]
    public void TheNodeComesBackBorrowedAndTheStageStatic()
    {
        Assert.Equal(
            (s_wide, "send"),
            Rules.Node($"xmip://localhost/{s_cluster.Name}/node/{s_wide}/SendPort/x"));
        Assert.Equal((s_receiver, string.Empty), Rules.Node(s_node));
        Assert.Equal((string.Empty, "receive"), Rules.Node($"{s_cluster.Scope}/t/ReceiveLocation"));
        Assert.Equal((string.Empty, string.Empty), Rules.Node(string.Empty));
    }

    [Fact]
    public void TheStageAndRoleWordsAndADeclarationCrossAndARefusalComesBackWhole()
    {
        Assert.Equal(["receive", "process", "send"], Rules.StageWords);
        Assert.Equal(
            ["operational", "monitoring", "receiving", "work-processing", "sending",
                "development", "storage", "witness"],
            Rules.RoleWords);
        Assert.True(Rules.TryDeclared(
            " sending + receiving ", out IReadOnlyList<string>? two, out string? none));
        Assert.Equal(["receiving", "sending"], two);
        Assert.Null(none);
        Assert.True(Rules.TryDeclared(
            "sending,receiving,work-processing", out IReadOnlyList<string>? three, out _));
        Assert.Equal(["receiving", "work-processing", "sending"], three);
        Assert.True(Rules.TryDeclared(string.Empty, out IReadOnlyList<string>? empty, out _));
        Assert.Empty(empty);
        Assert.Equal(["process"], Rules.RoleStages("work-processing"));
        Assert.Empty(Rules.RoleStages("monitoring"));
        Assert.Empty(Rules.RoleStages("storage"));
        Assert.Empty(Rules.RoleStages("witness"));
        Assert.Empty(Rules.RoleStages("process"));

        Assert.False(Rules.TryDeclared("Sending+relay", out _, out string? refusal));
        Assert.Equal(
            "REFUSED: no role is called Sending, relay; a node declares operational, " +
            "monitoring, receiving, work-processing, sending, development, storage, witness, or " +
            "nothing at all.",
            refusal);

        string many = string.Join(',', Enumerable.Range(0, 100).Select(n => $"word{n}"));

        Assert.False(Rules.TryDeclared(many, out _, out string? crowded));
        Assert.EndsWith("or nothing at all.", crowded, StringComparison.Ordinal);
    }

    /// <summary>What a node's roles say it is for crosses as
    /// <c>node::NodeRole::purpose</c> says it — each role with its meaning, one
    /// per line, in the order a declaration is said in — and a word that is
    /// no role is answered with its refusal.</summary>
    [Fact]
    public void APurposeCrossesWholeAndAStrangerIsRefused()
    {
        string[] lines = Rules.Purpose("monitoring, operational").Split('\n');

        Assert.Equal(2, lines.Length);
        Assert.StartsWith("operational: ", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("monitoring: ", lines[1], StringComparison.Ordinal);
        Assert.Equal("declares no role", Rules.Purpose(string.Empty));
        Assert.Equal(
            ["receiving", "work-processing", "sending"],
            Rules.Purpose("sending+receiving+work-processing").Split('\n')
                .Select(line => line[..line.IndexOf(':', StringComparison.Ordinal)]));

        string[] every = Rules.Purpose(string.Join(',', Rules.RoleWords)).Split('\n');

        Assert.Equal(
            ["operational", "monitoring", "receiving", "work-processing", "sending",
                "development", "storage", "witness"],
            every.Select(line => line[..line.IndexOf(':', StringComparison.Ordinal)]));
        Assert.StartsWith("REFUSED: no role is called relay", Rules.Purpose("relay"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EveryMoodCrossesWithAWordAColorAMeaningAndBackAgain()
    {
        foreach (HealthState state in Enum.GetValues<HealthState>())
        {
            string? word = Rules.Word(state);

            Assert.NotNull(word);
            Assert.NotNull(Rules.Color(state));
            Assert.EndsWith(".", Rules.Meaning(state), StringComparison.Ordinal);
            Assert.Equal(state, Rules.Named(word));
        }

        Assert.Contains("drill in", Rules.Meaning(HealthState.Holding), StringComparison.Ordinal);
        Assert.Null(Rules.Word((HealthState)42));
        Assert.Null(Rules.Color((HealthState)42));
        Assert.Null(Rules.Meaning((HealthState)42));
        Assert.Null(Rules.Named("Fine"));
    }

    [Fact]
    public void TheRollupCrossesAsFineOrHolding()
    {
        foreach (HealthState state in Enum.GetValues<HealthState>())
        {
            Assert.Equal(
                state == HealthState.Fine ? HealthState.Fine : HealthState.Holding,
                Rules.Rolled(state));
        }

        Assert.Throws<InvalidOperationException>(() => Rules.Rolled((HealthState)42));
    }

    [Fact]
    public void EveryCountedKindAndEveryStageCrossWithWhatTheOwnersSay()
    {
        // The header's names are the words, in snake case: WaitedMs is
        // waited_ms.
        foreach (Counted counted in Enum.GetValues<Counted>())
        {
            Assert.Equal(
                JsonNamingPolicy.SnakeCaseLower.ConvertName(counted.ToString()),
                Rules.CountedWord(counted));
            Assert.EndsWith(".", Rules.Meaning(counted), StringComparison.Ordinal);
        }

        Assert.Contains("milliseconds", Rules.Meaning(Counted.WaitedMs), StringComparison.Ordinal);
        Assert.Null(Rules.CountedWord((Counted)42));
        Assert.Null(Rules.Meaning((Counted)42));
        Assert.Equal(Counted.Streams, Rules.StageCounted("receive"));
        Assert.Equal(Counted.Journeys, Rules.StageCounted("process"));
        Assert.Equal(Counted.Messages, Rules.StageCounted("send"));
        Assert.Null(Rules.StageCounted("Receive"));
        Assert.Equal([true, false, true], Rules.StageWords.Select(Rules.Pausable));
        Assert.Null(Rules.Pausable("file"));
        Assert.Equal(
            ["Receive Location", "Subscription", "Send Port"],
            Rules.StageWords.Select(Rules.Location));
        Assert.Null(Rules.Location("capability"));
        Assert.Equal(
            ["Receive", "Work Process", "Send"], Rules.StageWords.Select(Rules.Title));
        Assert.Null(Rules.Title("Process"));
    }

    [Fact]
    public void ACapabilityRecordAndARunEntryCrossWithTheirNameAndARefusalKeepsIt()
    {
        DeclaredCapability? said = Rules.Published(
            $"{s_node}/capability",
            "declares sending,receiving; Node capabilities online, erp-direct; x");

        Assert.NotNull(said);
        Assert.Equal(s_receiver, said.Node);
        Assert.Empty(said.Refusal);
        Assert.Equal(["receiving", "sending"], said.Roles);
        Assert.Equal(["online", "erp-direct"], said.Capabilities);

        // More Node capabilities than the first ask has room for cross whole.
        string[] many = [.. Enumerable.Range(1, 12).Select(at => $"firewall-party-{at}")];
        DeclaredCapability? wide = Rules.Published(
            $"{s_node}/capability",
            $"declares receiving; Node capabilities {string.Join(", ", many)}; x");
        Assert.Equal(many, wide?.Capabilities);
        Assert.Null(Rules.Published($"{s_node}/ReceiveLocation", "declares sending"));

        DeclaredCapability refused = Rules.Published(
            $"{s_cluster.Scope}/node/{s_wide}/capability", "declares relay; no Node capability;")!;
        Assert.Equal(s_wide, refused.Node);
        Assert.Empty(refused.Roles);
        Assert.StartsWith("REFUSED:", refused.Refusal, StringComparison.Ordinal);

        DeclaredCapability entry = Rules.Entry($" {s_processor} =work-processing+sending");
        Assert.Equal(s_processor, entry.Node);
        Assert.Equal(["work-processing", "sending"], entry.Roles);
        Assert.Empty(Rules.Entry(s_sender).Roles);
        Assert.Equal(s_sender, Rules.Entry($"{s_sender}=relay").Node);
        Assert.NotEmpty(Rules.Entry($"{s_sender}=relay").Refusal);
    }

    [Fact]
    public void ManyCrossInOneCallAndComeBackAsPositionsWorstFirst()
    {
        DateTimeOffset seen = DateTimeOffset.UnixEpoch;
        HealthRecord[] records =
        [
            new($"{s_top}/a", HealthState.Fine, 0, string.Empty, seen),
            new($"xmip:///{s_wide}/d", HealthState.Done, 60, string.Empty, seen),
            new($"{s_top}/h", HealthState.Holding, 0, string.Empty, seen),
            new($"{s_top}/e", HealthState.Done, 90, string.Empty, seen),
        ];

        Assert.Equal([2, 3, 1, 0], Rules.WorstFirst(records));
        Assert.Empty(Rules.WorstFirst([]));
        Assert.Throws<InvalidOperationException>(() => Rules.WorstFirst(
            [new HealthRecord($"{s_top}/a", (HealthState)42, 0, string.Empty, seen)]));
    }

    [Fact]
    public void AMissingLibraryAnswersNullWithTheReason()
    {
        using TestFolder folder = new("operate-runtime-missing");
        string missing = folder.Inside("no-such-xmip-runtime.dll");

        Assert.False(RuntimeRules.TryLoad(missing, out RuntimeRules? rules, out string? reason));
        Assert.Null(rules);
        Assert.Contains(missing, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAuditRecordCrossesToTheCapabilityAndLandsInTheDirectoryItWasTold()
    {
        using TestFolder directory = new("operate-audit");

        AuditOutcome outcome = Rules.Audit.Record(
            "Xmip.Operate.Test",
            directory.Path,
            "probe",
            AuditPhase.Begin,
            AuditSeverity.Information,
            "written by the Operate model's own test",
            new Dictionary<string, string> { ["url"] = "http://127.0.0.1:5087", ["ö"] = "å" });

        Assert.Equal(new AuditRecordKept(AuditKept.Persisted, string.Empty), outcome.Value);
        string text = File.ReadAllText(directory.Inside("audit.toml"));
        Assert.Contains("program = \"Xmip.Operate.Test\"", text, StringComparison.Ordinal);
        Assert.Contains("\"url\" = \"http://127.0.0.1:5087\"", text, StringComparison.Ordinal);
        Assert.Contains("\"ö\" = \"å\"", text, StringComparison.Ordinal);
    }
}
