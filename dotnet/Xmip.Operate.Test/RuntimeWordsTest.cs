using System.Text.Json;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeWords"/> crosses section 28.3 of <c>xmip_operate.h</c>
/// to the runtime this estate built. The words, the sentences and the order
/// are tested in Rust, where they are written (<c>operate::surface</c>, abi's
/// <c>status_meaning</c> and <c>boundaries</c>); these prove the crossing:
/// each answer whole and in its shape, and a refusal carried as the
/// runtime's sentence.
/// </summary>
public sealed class RuntimeWordsTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    private static RuntimeWords Words => RuntimeRulesTest.Rules.Sentences;

    [Fact]
    public void AKnownCodeCarriesTheHeadersNameAndItsEnglish()
    {
        StatusMeaning timeout = Words.Meaning(XmipStatus.Timeout);

        Assert.True(timeout.Known);
        Assert.Equal("Timeout", timeout.Name);
        Assert.NotEmpty(timeout.Meaning);
        Assert.Equal(timeout.Meaning, RuntimeWords.Explain(XmipStatus.Timeout));
        Assert.True(timeout.Retryable);
        Assert.False(timeout.Terminal);
    }

    [Fact]
    public void ATerminalCodeIsNeverRetryable()
    {
        StatusMeaning panic = Words.Meaning(XmipStatus.Panic);

        Assert.True(panic.Terminal);
        Assert.False(panic.Retryable);
    }

    [Fact]
    public void ACodeTheHeaderDoesNotDefineIsUnknownInLowerCaseAndNothingElse()
    {
        StatusMeaning stranger = Words.Meaning((XmipStatus)4711);

        Assert.False(stranger.Known);
        Assert.Equal(StatusMeaning.Unknown, stranger.Name);
        Assert.Equal((XmipStatus)4711, stranger.Code);
        Assert.False(stranger.Retryable);
        Assert.False(stranger.Terminal);
        Assert.Equal("not a status this build knows", stranger.Meaning);
    }

    [Fact]
    public void BothBoundariesAreTheHeadersConstants()
    {
        AbiBoundaries current = Words.Boundaries();
        string suffix = OperatingSystem.IsWindows() ? ".dll"
            : OperatingSystem.IsMacOS() ? ".dylib" : ".so";

        Assert.Equal(ModuleAbi.AbiVersion, current.ModuleVersion);
        Assert.Equal(ModuleAbi.Entrypoint, current.ModuleEntrypoint);
        Assert.EndsWith(suffix, current.ModuleLibraryFileName, StringComparison.Ordinal);
        Assert.Equal(OperateAbi.Version, current.OperateVersion);
        Assert.Equal(OperateAbi.Entrypoint, current.OperateEntrypoint);
    }

    [Fact]
    public void TheFixedWordsAreReadOnceAndSayTheOutcomes()
    {
        Assert.Equal("taken", Words.OutcomeWord(Acted.Taken));
        Assert.Equal("asked", Words.OutcomeWord(Acted.Asked));
        Assert.Equal("refused", Words.OutcomeWord(Acted.Refused));
        Assert.Equal("uncertain", Words.OutcomeWord(Acted.Uncertain));
        Assert.Equal(
            (Acted.Asked, "asked"), Words.ActOutcome(XmipStatus.Again));
        Assert.Equal("subscription", Words.Columns(NounList.Subscriptions)[0]);
        Assert.Equal("received", Words.Columns(NounList.DeadMessages)[0]);
    }

    [Fact]
    public void AListIsAnsweredByPlaceOrRefusedInWords()
    {
        string list = $$"""
            {"subscriptions":[
              {"node":"{{s_cluster.NodeScope(1)}}","name":"Orders"},
              {"node":"{{s_cluster.NodeScope(0)}}","name":"billing"},
              {"node":"{{s_cluster.NodeScope(0)}}","name":"Audit"}]}
            """;

        Assert.True(
            Words.TryListQuery(
                NounList.Subscriptions, list, "{}", out JsonDocument? ordinal, out string? refused),
            refused);
        using JsonDocument read = ordinal;
        int[] places =
        [
            .. read.RootElement.GetProperty("places").EnumerateArray()
                .Select(at => at.GetInt32()),
        ];

        Assert.Equal([2, 0, 1], places);
        Assert.False(Words.TryListQuery(
            NounList.Subscriptions, list, """{"sort":"colour"}""", out _, out refused));
        Assert.StartsWith("REFUSED: 'colour' is no column", refused, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowsWordsAndALongSentenceCrossWhole()
    {
        string longer = new('x', 1000);

        string node = s_cluster.NodeScope(0);

        Assert.Equal(
            $"{node}/subscription/Orders",
            Words.ListWord(ListWord.SubscriptionScope, node, "Orders"));
        Assert.Equal("party", Words.ListWord(ListWord.EventWho, string.Empty, "party"));
        Assert.Contains(
            longer, Words.ActSaid(Acted.Refused, longer), StringComparison.Ordinal);
        Assert.Equal("someone", Words.Who("someone", "user"));
        Assert.Equal("user", Words.Who(null, "user"));
    }
}
