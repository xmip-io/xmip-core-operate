using Xmip.Abi.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// <see cref="ReportCatalog"/> reads every Report and one opened from the
/// runtime this estate built (ADR-0072, amendment 2026-11-10): the kinds and
/// their words, each entry's kind, availability and last probe, a probe's
/// tally and rows and one row in full — every word the runtime's, what a row
/// and its detail are called and what opening did among them, none listed
/// here (amendment 2026-12-09). Which Reports there are is <c>xmip-core-report</c>'s
/// and tested there; an entry is found here by what it holds, never by its
/// name.
/// </summary>
public sealed class ReportCatalogTest : IDisposable
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // A publication, as a surface holds one: the fixture a snapshot reads.
    private static readonly string s_published =
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixture", "cluster.xmip"));

    private readonly TestFolder _directory = new("surface-report");

    private ProgramAudit Audit => new("Xmip.Surface.Test", _directory.Path);

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void EveryEntrySaysItsKindInTheRuntimesWords()
    {
        ReportListing listing = ReportCatalog.List(Audit);

        Assert.Equal(Enum.GetValues<ReportKind>(), listing.Kinds.Select(words => words.Kind));
        Assert.All(listing.Kinds, words =>
        {
            Assert.NotEmpty(words.Word);
            Assert.NotEmpty(words.Name);
            Assert.NotEmpty(words.Meaning);
        });
        Assert.All(listing.Entries, entry => Assert.Same(
            listing.Kinds.Single(words => words.Kind == entry.Kind), entry.Words));
        Assert.Null(listing.Unread);

        // A quick entry available is presented by a reader of the header; one
        // not yet available says so and has nothing to open. Every Report of
        // Xmip's own is available since the Permission, Firewall & Proxy Report (ADR-0072,
        // amendment 2026-12-10), so one not yet available is a module's.
        Assert.Contains(listing.Entries, entry => entry is
        {
            Kind: ReportKind.ExistingData, Available: true, ReadBy: not null, Expect: null,
        });
        Assert.All(listing.Entries.Where(entry => !entry.Available), entry => Assert.True(
            entry is { ReadBy: null, Parameter: null, Expect: not null }, entry.Name));
        ReportEntry quest = Probing(listing);
        Assert.NotEmpty(quest.Levels);
        Assert.NotNull(quest.Row);
        Assert.True(quest.Opens);
        Assert.Null(quest.TookMilliseconds);
        Assert.NotNull(quest.Expect);
        Assert.All(
            listing.Entries.Where(entry => entry.ReadBy is not null),
            entry => Assert.False(entry.Opens, $"{entry.Name} opens at its own reader"));
    }

    [Fact]
    public void AProbeIsReadAtEachLevelAndListedAsTheLastProbe()
    {
        ReportEntry quest = Probing(ReportCatalog.List(Audit));
        ReportProbe probe = new(quest.Name, s_cluster.Path)
        {
            Parameter = quest.Parameter?.Choices[0],
            Node = s_cluster.WithRole("storage"),
        };

        ReportProbed probed = ReportCatalog.Open(probe, Audit);

        Assert.Equal(quest.Name, probed.Report);
        Assert.Equal(s_cluster.WithRole("storage"), probed.Node);
        Assert.NotEmpty(probed.Title);
        Assert.NotEmpty(probed.Rows);
        Assert.Equal(quest.Row, probed.Row);
        Assert.NotEmpty(probed.Detail);
        Assert.Equal("probed", probed.Done);
        Assert.NotEmpty(probed.Tally);
        Assert.Equal(probed.Rows.Count, probed.Tally.Sum(count => count.Count));
        Assert.All(
            probed.Rows,
            row => Assert.Contains(probed.Tally, count => count.State == row.State));
        Assert.Null(probed.Full);

        ReportRow row = probed.Rows[0];
        ReportFull full = ReportCatalog.Open(probe with { Row = row.Name }, Audit)
            .Full ?? throw new InvalidOperationException("no row in full");
        Assert.Equal((row.Name, row.Detail, row.State), (full.Name, full.Detail, full.State));
        Assert.NotEmpty(full.Says);

        ReportEntry probedLast = Probing(ReportCatalog.List(Audit));
        Assert.NotNull(probedLast.TookMilliseconds);
        Assert.NotNull(probedLast.ProbedAt);
    }

    [Fact]
    public void ARefusalIsTheRuntimesSentenceAndAnUnknownNameNamesThoseThereAre()
    {
        ReportListing listing = ReportCatalog.List(Audit);
        ReportEntry quick = listing.Entries.First(entry => entry.ReadBy is not null);

        // A cluster's file and no node: the Report is refused for what it is,
        // before the file is read.
        ReportProbe probe = new(quick.Name, s_cluster.Path);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(
            () => ReportCatalog.Open(probe, Audit));
        Assert.StartsWith("REFUSED:", refused.Message, StringComparison.Ordinal);
        Assert.Contains(quick.ReadBy!, refused.Message, StringComparison.Ordinal);

        InvalidOperationException unknown = Assert.Throws<InvalidOperationException>(
            () => ReportCatalog.Named(Audit, "nowhere"));
        Assert.StartsWith("REFUSED:", unknown.Message, StringComparison.Ordinal);
        Assert.Contains(quick.Name, unknown.Message, StringComparison.Ordinal);

        ReportListing one = ReportCatalog.Named(Audit, quick.Name);
        Assert.Equal(listing.Kinds, one.Kinds);
        ReportEntry named = Assert.Single(one.Entries);
        Assert.Equal(
            (quick.Name, quick.Kind, quick.ReadBy), (named.Name, named.Kind, named.ReadBy));
    }

    [Fact]
    public void AnAnswerWithoutATallyOrATitleReadsAsNoneAndNeverAsZeros()
    {
        ReportProbed probed = ReportCatalog.Probed(
            """{"report":"A module's","node":"n","row":"finding","took_ms":1,"found":true}""");

        Assert.Empty(probed.Tally);
        Assert.Empty(probed.Rows);
        Assert.Empty(probed.Title);
        Assert.Equal("finding", probed.Row);
        Assert.Empty(probed.Detail);
        Assert.Null(probed.Full);
    }

    [Fact]
    public void ARowsBehindAndActionsAreReadMemberByMember()
    {
        ReportProbed probed = ReportCatalog.Probed(
            """
            {"report":"Q","node":"n","row":"requirement","detail":"citation","done":"read",
             "took_ms":3,"title":"T",
             "tally":[{"state":"evidence","count":0},{"state":"gap","count":1}],
             "rows":[{"name":"r","detail":"c","state":"gap"}],
             "full":{"name":"r","detail":"c","state":"gap","says":"s",
              "behind":[{"kind":"location","side":"receive","name":"in"}],
              "actions":[{"kind":"configure","setting":"k","says":"set k"},
                         {"kind":"outside","says":"o"}]}}
            """);

        ReportFull full = probed.Full!;
        Assert.Equal(("citation", "read", "c"), (probed.Detail, probed.Done, full.Detail));
        Assert.Equal("c", probed.Rows[0].Detail);
        Assert.Equal(3, probed.TookMilliseconds);
        Assert.Null(probed.Parameter);
        Assert.Equal(["evidence 0", "gap 1"], probed.Tally.Select(count => $"{count}"));
        Assert.Equal("location: receive in", full.Behind[0].ToString());
        Assert.Equal(["configure k: set k", "outside: o"], full.Actions.Select(a => $"{a}"));
    }

    [Fact]
    public void AQuestTakingNoParameterOpensItsRowsAndCountsFromThePublicationGiven()
    {
        ReportEntry quest = ReportCatalog.List(Audit).Entries.First(entry => entry is
        {
            Kind: ReportKind.Quest, Available: true, Parameter: null, Row: "crossing",
        });
        ReportProbe probe = new(quest.Name, s_cluster.Path)
        {
            Node = s_cluster.WithRole("receiving"),
        };

        ReportProbed probed = ReportCatalog.Open(probe, Audit);

        Assert.Null(probed.Parameter);
        Assert.NotEmpty(probed.Detail);
        Assert.NotEmpty(probed.Rows);
        Assert.Equal(probed.Rows.Count, probed.Tally.Sum(count => count.Count));
        Assert.All(probed.Rows, row => Assert.NotEmpty(row.Name));
        ReportRow first = probed.Rows[0];
        ReportFull full = ReportCatalog.Open(probe with { Row = first.Name }, Audit).Full
            ?? throw new InvalidOperationException("no row in full");
        Assert.Equal(
            (first.Name, first.Detail, first.State), (full.Name, full.Detail, full.State));
        Assert.NotEmpty(full.Says);

        // Given the publication a surface holds, it counts from it: every
        // row in the tally, the rows in the tally's order.
        ReportProbed counted = ReportCatalog.Open(probe with { Publication = s_published }, Audit);
        string[] order = [.. counted.Tally.Select(count => count.State)];
        int[] at = [.. counted.Rows.Select(row => Array.IndexOf(order, row.State))];
        Assert.Equal(counted.Rows.Count, counted.Tally.Sum(count => count.Count));
        Assert.DoesNotContain(-1, at);
        Assert.Equal(at.Order(), at);
    }

    [Fact]
    public void AQuestTakingAParameterIgnoresThePublicationItIsGiven()
    {
        ReportEntry quest = ReportCatalog.List(Audit).Entries.First(entry => entry is
        {
            Kind: ReportKind.Quest, Available: true, Parameter: not null,
        });
        ReportProbe probe = new(quest.Name, s_cluster.Path)
        {
            Parameter = quest.Parameter?.Choices[0],
            Node = s_cluster.WithRole("storage"),
        };

        ReportProbed alone = ReportCatalog.Open(probe, Audit);
        ReportProbed given = ReportCatalog.Open(probe with { Publication = s_published }, Audit);

        Assert.Equal(alone.Rows, given.Rows);
    }

    // The first Quest's entry that is built: the one a probe opens.
    private static ReportEntry Probing(ReportListing listing)
    {
        return listing.Entries.First(entry => entry is
        {
            Kind: ReportKind.Quest, Available: true,
        });
    }
}
