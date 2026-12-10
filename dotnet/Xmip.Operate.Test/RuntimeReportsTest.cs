using System.Text.Json;
using System.Text.Json.Nodes;
using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeReports"/> crosses section 25 of <c>xmip_operate.h</c>
/// to the runtime this estate built (ADR-0072, amendment 2026-11-10). The
/// list, each entry's kind and every refusal are tested in Rust, where they
/// are written (<c>xmip-core-report</c>'s <c>catalog</c> and <c>answer</c>);
/// these prove the crossing: the answer whole and in the header's shape, each
/// kind the header's number, and a refusal carried as the runtime's sentence.
/// </summary>
public sealed class RuntimeReportsTest
{
    private static RuntimeReports Reports => RuntimeRulesTest.Reports;

    [Fact]
    public void TheListComesBackAsTheHeadersJsonEachKindTheHeadersNumber()
    {
        using TestFolder directory = new("operate-reports");

        using JsonDocument listed = JsonDocument.Parse(Asked(
            Reports, "list", new JsonObject { ["directory"] = directory.Path }.ToJsonString()));
        JsonElement[] kinds = [.. listed.RootElement.GetProperty("kinds").EnumerateArray()];
        JsonElement[] reports =
            [.. listed.RootElement.GetProperty("reports").EnumerateArray()];

        Assert.Equal(
            Enum.GetValues<ReportKind>().Select(kind => (int)kind),
            kinds.Select(kind => kind.GetProperty("kind").GetInt32()));
        Assert.All(kinds, kind => Assert.NotEmpty(kind.GetProperty("name").GetString()!));
        Assert.NotEmpty(reports);
        Assert.All(reports, report => Assert.True(Enum.IsDefined(
            (ReportKind)report.GetProperty("kind").GetInt32())));
        Assert.Contains(
            reports, report => report.GetProperty("kind").GetInt32() == (int)ReportKind.Quest
                && report.GetProperty("available").GetBoolean());
    }

    [Fact]
    public void AnAnswerLongerThanTheRoomIsAskedForAgainAndComesBackWhole()
    {
        using TestFolder directory = new("operate-reports-room");

        string arguments = new JsonObject { ["directory"] = directory.Path }.ToJsonString();
        string whole = Asked(Reports, "list", arguments);

        Assert.True(whole.Length > 16, whole);
        Assert.Equal(whole, Asked(RuntimeReports.Starting(16), "list", arguments));
    }

    [Fact]
    public void AProbeAskedAgainForRoomIsAuditedOnce()
    {
        using TestFolder directory = new("operate-reports-once");
        TestCluster cluster = TestCluster.Read();

        string listed = Asked(
            Reports, "list", new JsonObject { ["directory"] = directory.Path }.ToJsonString());
        using JsonDocument list = JsonDocument.Parse(listed);
        JsonElement quest = list.RootElement.GetProperty("reports").EnumerateArray().First(
            report => report.GetProperty("kind").GetInt32() == (int)ReportKind.Quest
                && report.GetProperty("available").GetBoolean());
        JsonObject arguments = new()
        {
            ["report"] = quest.GetProperty("name").GetString(),
            ["configuration"] = cluster.Path,
            ["node"] = cluster.WithRole("storage"),
            ["program"] = "Xmip.Operate.Test",
            ["directory"] = directory.Path,
        };

        if (quest.TryGetProperty("parameter", out JsonElement parameter))
        {
            arguments["parameter"] =
                parameter.GetProperty("choices").EnumerateArray().First().GetString();
        }

        using JsonDocument probed =
            JsonDocument.Parse(
                Asked(RuntimeReports.Starting(16), "open", arguments.ToJsonString()));

        Assert.True(probed.RootElement.TryGetProperty("took_ms", out _));
        Assert.Equal(
            1,
            File.ReadAllLines(directory.Inside("audit.toml")).Count(
                line => line.Contains("\"quest.probe\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void AQuestTakingNoParameterAnswersInTheOneShapeEveryRowNamedWithItsDetail()
    {
        using TestFolder directory = new("operate-reports-crossings");
        TestCluster cluster = TestCluster.Read();

        using JsonDocument list = JsonDocument.Parse(Asked(
            Reports, "list", new JsonObject { ["directory"] = directory.Path }.ToJsonString()));
        JsonElement quest = list.RootElement.GetProperty("reports").EnumerateArray().First(
            report => report.GetProperty("kind").GetInt32() == (int)ReportKind.Quest
                && report.GetProperty("available").GetBoolean()
                && !report.TryGetProperty("parameter", out _));
        JsonObject arguments = new()
        {
            ["report"] = quest.GetProperty("name").GetString(),
            ["configuration"] = cluster.Path,
            ["node"] = cluster.WithRole("receiving"),
            ["program"] = "Xmip.Operate.Test",
            ["directory"] = directory.Path,
        };

        using JsonDocument probed =
            JsonDocument.Parse(Asked(Reports, "open", arguments.ToJsonString()));
        JsonElement root = probed.RootElement;
        JsonElement[] rows = [.. root.GetProperty("rows").EnumerateArray()];
        string[] members = ["name", "detail", "state"];

        Assert.NotEmpty(root.GetProperty("detail").GetString()!);
        Assert.NotEmpty(rows);
        Assert.False(root.TryGetProperty("parameter", out _));
        Assert.All(rows, row => Assert.All(
            members,
            member => Assert.Equal(JsonValueKind.String, row.GetProperty(member).ValueKind)));
    }

    [Fact]
    public void ARefusalIsCarriedAsTheRuntimesSentence()
    {
        Assert.False(Reports.TryAsk("nothing", "{}", out _, out string? refused));
        Assert.StartsWith("REFUSED:", refused, StringComparison.Ordinal);
        Assert.Contains("\"nothing\"", refused, StringComparison.Ordinal);
    }

    private static string Asked(RuntimeReports reports, string act, string arguments)
    {
        return reports.TryAsk(act, arguments, out string? answer, out string? refused)
            ? answer
            : throw new InvalidOperationException(refused);
    }
}
