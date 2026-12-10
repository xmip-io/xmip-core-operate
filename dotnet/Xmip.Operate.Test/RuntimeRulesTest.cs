using System.Text.Json;
using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeRules"/> crosses section 7 of <c>xmip_operate.h</c> to
/// the runtime this estate built — the library the model's project copies
/// beside every test assembly — and brings back what the owning crate says.
/// The rules themselves are tested once, in Rust, where they are written
/// (<c>observe</c>'s <c>scope.rs</c> and <c>health.rs</c>, <c>node</c>'s
/// <c>stage.rs</c>); these prove the crossing: strings in and out, the fill
/// shape, a refusal carried whole and every mood.
/// </summary>
public sealed class RuntimeRulesTest
{
    private static readonly Lazy<RuntimeRules> Loaded = new(() =>
    {
        string[] beside = Directory.GetFiles(AppContext.BaseDirectory, "*xmip_core_operate.*");

        Assert.True(
            beside.Length == 1,
            $"no runtime beside {AppContext.BaseDirectory}: cargo build in " +
            "module/core/operation/operate, then build this project");

        RuntimeRules rules = RuntimeRules.Load(beside[0], out string reason)
            ?? throw new InvalidOperationException(reason);

        // Being in this process admits a subscriber to nothing: the tests
        // hand the hub a policy, as a hosting program does, and a subscriber
        // still has to prove to be a Party.
        rules.Events.AuthorizeBy(RuntimeEventsTest.Allowed);
        return rules;
    });

    /// <summary>The runtime this estate built, loaded once for every test
    /// that crosses to it.</summary>
    internal static RuntimeRules Rules => Loaded.Value;

    private static readonly TestCluster Cluster = TestCluster.Read();

    // The test cluster's nodes by what each declares; a name made from the
    // receiving node's that carries what is not ASCII across; and the
    // receiving node directly beneath the root and beneath its cluster.
    private static readonly string Receiver = Cluster.WithRole("receiving");
    private static readonly string Processor = Cluster.WithRole("work-processing");
    private static readonly string Sender = Cluster.WithRole("sending");
    private static readonly string Wide = $"{Receiver}ö";
    private static readonly string Top = $"xmip:///{Receiver}";
    private static readonly string Node = $"{Cluster.Scope}/node/{Receiver}";

    /// <summary>A scope, a candidate, and whether the one holds the other.</summary>
    public static TheoryData<string, string, bool> Containment => new()
    {
        { Top, $"{Top}/ReceiveLocation/a", true },
        { Top, $"{Top}x", false },
        { "", Top, true },
        { $"xmip://localhost/{Receiver}", $"{Top}/ReceiveLocation", true },
        { $"{Top}/ReceiveLocation", Top, false },
        { $"xmip:///{Wide}/å", $"xmip:///{Wide}/å/ä", true },
    };

    /// <summary>A candidate, a pattern, and whether the one matches the other.</summary>
    public static TheoryData<string, string, bool> Wildcards => new()
    {
        { Node, $"{Cluster.Name.ToLowerInvariant()}/NODE/{Receiver[..1]}*", true },
        { Node, $"{Cluster.Scope}/node", false },
        { $"xmip:///{Wide}/å", $"xmip:///{Wide.ToUpperInvariant()}/?", true },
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
            [Receiver, "ReceiveLocation", "orders"],
            Rules.Parts($"xmip://localhost:9000/{Receiver}/ReceiveLocation/orders/"));
        Assert.Equal([Wide, "å"], Rules.Parts($"xmip:///{Wide}/å"));
        Assert.Empty(Rules.Parts("xmip:///"));

        string deep = "xmip:///" + string.Join('/', Enumerable.Range(0, 40));

        Assert.Equal(40, Rules.Parts(deep).Length);
    }

    [Fact]
    public void TheNodeComesBackBorrowedAndTheStageStatic()
    {
        Assert.Equal(
            (Wide, "send"),
            Rules.Node($"xmip://localhost/{Cluster.Name}/node/{Wide}/SendPort/x"));
        Assert.Equal((Receiver, string.Empty), Rules.Node(Node));
        Assert.Equal((string.Empty, "receive"), Rules.Node($"{Cluster.Scope}/t/ReceiveLocation"));
        Assert.Equal((string.Empty, string.Empty), Rules.Node(string.Empty));
    }

    [Fact]
    public void TheStageAndRoleWordsAndADeclarationCrossAndARefusalComesBackWhole()
    {
        Assert.Equal(["receive", "process", "send"], Rules.StageWords);
        Assert.Equal(
            ["operational", "monitoring", "receiving", "work-processing", "sending",
                "development", "storage"],
            Rules.RoleWords);
        Assert.Equal(
            ["receiving", "sending"], Rules.Declared(" sending + receiving ", out string none));
        Assert.Empty(none);
        Assert.Equal(
            ["receiving", "work-processing", "sending"],
            Rules.Declared("sending,receiving,work-processing", out _));
        Assert.Empty(Rules.Declared(string.Empty, out _));
        Assert.Equal(["process"], Rules.RoleStages("work-processing"));
        Assert.Empty(Rules.RoleStages("monitoring"));
        Assert.Empty(Rules.RoleStages("storage"));
        Assert.Empty(Rules.RoleStages("process"));

        Assert.Empty(Rules.Declared("Sending+relay", out string refusal));
        Assert.Equal(
            "REFUSED: no role is called Sending, relay; a node declares operational, " +
            "monitoring, receiving, work-processing, sending, development, storage, or " +
            "nothing at all.",
            refusal);

        string many = string.Join(',', Enumerable.Range(0, 100).Select(n => $"word{n}"));

        Assert.Empty(Rules.Declared(many, out string crowded));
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
                "development", "storage"],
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
            $"{Node}/capability",
            "declares sending,receiving; Node capabilities online, erp-direct; x");

        Assert.NotNull(said);
        Assert.Equal(Receiver, said.Node);
        Assert.Empty(said.Refusal);
        Assert.Equal(["receiving", "sending"], said.Roles);
        Assert.Equal(["online", "erp-direct"], said.Capabilities);

        // More Node capabilities than the first ask has room for cross whole.
        string[] many = [.. Enumerable.Range(1, 12).Select(at => $"firewall-party-{at}")];
        DeclaredCapability? wide = Rules.Published(
            $"{Node}/capability",
            $"declares receiving; Node capabilities {string.Join(", ", many)}; x");
        Assert.Equal(many, wide?.Capabilities);
        Assert.Null(Rules.Published($"{Node}/ReceiveLocation", "declares sending"));

        DeclaredCapability refused = Rules.Published(
            $"{Cluster.Scope}/node/{Wide}/capability", "declares relay; no Node capability;")!;
        Assert.Equal(Wide, refused.Node);
        Assert.Empty(refused.Roles);
        Assert.StartsWith("REFUSED:", refused.Refusal, StringComparison.Ordinal);

        DeclaredCapability entry = Rules.Entry($" {Processor} =work-processing+sending");
        Assert.Equal(Processor, entry.Node);
        Assert.Equal(["work-processing", "sending"], entry.Roles);
        Assert.Empty(Rules.Entry(Sender).Roles);
        Assert.Equal(Sender, Rules.Entry($"{Sender}=relay").Node);
        Assert.NotEmpty(Rules.Entry($"{Sender}=relay").Refusal);
    }

    [Fact]
    public void ManyCrossInOneCallAndComeBackAsPositionsWorstFirst()
    {
        DateTimeOffset seen = DateTimeOffset.UnixEpoch;
        HealthRecord[] records =
        [
            new($"{Top}/a", HealthState.Fine, 0, string.Empty, seen),
            new($"xmip:///{Wide}/d", HealthState.Done, 60, string.Empty, seen),
            new($"{Top}/h", HealthState.Holding, 0, string.Empty, seen),
            new($"{Top}/e", HealthState.Done, 90, string.Empty, seen),
        ];

        Assert.Equal([2, 3, 1, 0], Rules.WorstFirst(records));
        Assert.Empty(Rules.WorstFirst([]));
        Assert.Throws<InvalidOperationException>(() => Rules.WorstFirst(
            [new HealthRecord($"{Top}/a", (HealthState)42, 0, string.Empty, seen)]));
    }

    [Fact]
    public void AMissingLibraryAnswersNullWithTheReason()
    {
        using TestFolder folder = new("operate-runtime-missing");
        string missing = folder.Inside("no-such-xmip-runtime.dll");

        Assert.Null(RuntimeRules.Load(missing, out string reason));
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

        Assert.Equal(new AuditOutcome.Kept(AuditKept.Persisted, string.Empty), outcome.Value);
        string text = File.ReadAllText(directory.Inside("audit.toml"));
        Assert.Contains("program = \"Xmip.Operate.Test\"", text, StringComparison.Ordinal);
        Assert.Contains("\"url\" = \"http://127.0.0.1:5087\"", text, StringComparison.Ordinal);
        Assert.Contains("\"ö\" = \"å\"", text, StringComparison.Ordinal);
    }
}
