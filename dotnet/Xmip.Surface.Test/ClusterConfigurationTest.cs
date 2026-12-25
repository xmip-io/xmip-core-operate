namespace Xmip.Surface.Test;

/// <summary>
/// The desktop edits the cluster's <c>cluster.xmip</c> and nothing else
/// (ADR-0031, amendment 2026-10-05), and every view, edit and refusal is the
/// runtime's (<c>xmip_operate.h</c> section 10): what is asserted here is
/// what the runtime this estate built answers.
/// </summary>
public sealed class ClusterConfigurationTest : IDisposable
{
    private readonly RoleContext _publisher =
        new(Role.Developer, RoleAssignment.ProcessCaller()) { Isolated = true };
    private readonly TestFolder _directory = new("cluster-configuration");

    [Fact]
    public void ItOpensOnTheClusterItsNodesAndEveryArtifactKind()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);

        Assert.Equal(Estate.Cluster.Name, cluster.Name);
        Assert.Equal(Estate.Cluster.Nodes.Take(2), cluster.Nodes);
        Assert.Equal("cluster", cluster.Views.Views[0].Kind);

        // The kinds are the runtime's, Parties, Modules and the calls to
        // compiled units among them.
        foreach (string kind in new[] { "party", "module", "prepare", "transformation" })
        {
            Assert.NotNull(cluster.Views.Of(kind));
        }

        Assert.Contains(
            cluster.Views.Of("receive-location")!.Entries,
            entry => entry.Name == Estate.Location);
    }

    [Fact]
    public void AnEntryIsOfferedWhatItMayBeSetAndAPartyAnIdentity()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        ArtifactEntry location = cluster.Views.Of("receive-location")!.Entries[0];

        Assert.Contains(location.Offered, offered => offered.Key == "prepare");
        Assert.True(
            cluster.TryEdit(
                new EntryAddition(["parties"], "party-x", [new(["identities"], "[]", "")]),
                out string refusal),
            refusal);
        ArtifactEntry party = cluster.Views.Of("party")!.Entries[0];
        OfferedKey identities = party.Offered.Single(offered => offered.Key == "identities");
        Assert.Contains(identities.Elements, inner => inner.Key == "purpose"
            && inner.Choices.Contains("receive"));
        Assert.Contains(identities.Elements, inner => inner.Key == "secret");
        Assert.True(
            cluster.TryEdit(
                new ElementAddition(
                    party.Section, ["identities"],
                    [new(["mechanism"], "\"mutual-tls\"", ""), new(["purpose"], "\"receive\"", ""),
                     new(["value"], "\"CN=party-x\"", "")]),
                out refusal),
            refusal);
        Assert.Contains("CN=party-x", cluster.Text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether a Port or Location takes large Messages is offered where it
    /// is designed and explained offered or written, and so are the large
    /// lane's two <c>[tuning]</c> keys: each meaning is its declaration's, as
    /// the runtime answers it (ADR-0018, amendment 2026-12-03).
    /// </summary>
    [Fact]
    public void TheLargeMessageSwitchAndTheLargeLanesTuningAreOfferedAndExplained()
    {
        ClusterConfiguration cluster = Estate.Large(_directory.Path);

        ArtifactEntry port = cluster.Views.Of("receive-port")!.Entries.Single();
        OfferedKey offered = port.Offered.Single(key => key.Key == "allow_large_message");
        Assert.Equal("boolean", offered.Kind);
        Assert.Contains("large Messages", offered.Meaning, StringComparison.Ordinal);

        ArtifactEntry sends = cluster.Views.Of("send-port")!.Entries
            .Single(entry => entry.Name == Estate.LargeSendPort);
        Assert.Equal(offered.Meaning, Field(sends, "allow_large_message").Meaning);
        Assert.Empty(Field(sends, "name").Meaning);

        ArtifactEntry tuning = cluster.Views.Of("cluster")!.Entries
            .Single(entry => entry.Name == "tuning");
        Assert.Contains(
            "large lane", Field(tuning, "large_threads").Meaning, StringComparison.Ordinal);
        Assert.Contains(
            "large Messages",
            tuning.Offered.Single(key => key.Key == "large_chunks_per_thread").Meaning,
            StringComparison.Ordinal);
    }

    // The value an entry writes at the one key named.
    private static ArtifactField Field(ArtifactEntry entry, string key)
    {
        return entry.Fields.Single(field => field.Key.SequenceEqual([key]));
    }

    [Fact]
    public void AValueIsEditedInPlaceAndTheRestIsKept()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        ArtifactEntry location = cluster.Views.Of("receive-location")!.Entries[0];

        Assert.True(
            cluster.TryEdit(
                new ValueAssignment(location.Section, ["address"], "\"C:/xmip/elsewhere\""),
                out string refusal),
            refusal);

        Assert.True(cluster.Changed);
        Assert.Contains("C:/xmip/elsewhere", cluster.Text, StringComparison.Ordinal);
        Assert.Contains(Estate.Comment, cluster.Text, StringComparison.Ordinal);
        Assert.Contains(
            cluster.Views.Of("receive-location")!.Entries[0].Fields,
            field => field.Value == "\"C:/xmip/elsewhere\"");
    }

    [Fact]
    public void EntriesAndNodesAreAddedAndRemovedThroughTheRuntime()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        ArtifactView sends = cluster.Views.Of("send-location")!;
        ArtifactPlace place = sends.Places.First(at => at.Scope == "cluster");

        // The runtime refuses an entry that would not read, naming what it
        // misses; given its values, the entry is added, and a Location the
        // designer creates says start = true (the owner, 2026-10-13).
        Assert.False(
            cluster.TryEdit(new EntryAddition(place.Section, "out"), out string r0));
        Assert.Contains("address", r0, StringComparison.Ordinal);
        ArtifactField[] values =
        [
            new(["address"], "\"C:/xmip/out\"", ""),
        ];
        Assert.True(
            cluster.TryEdit(new EntryAddition(place.Section, "out", values), out string r1),
            r1);
        ArtifactEntry added = Assert.Single(cluster.Views.Of("send-location")!.Entries);
        Assert.Equal("out", added.Name);
        Assert.Contains(
            added.Fields, field => field.Key.SequenceEqual(["start"]) && field.Value == "true");

        Assert.True(cluster.TryEdit(new EntryRemoval(added.Section), out string r2), r2);
        Assert.Empty(cluster.Views.Of("send-location")!.Entries);

        string third = Estate.Cluster.Nodes[2];
        Assert.True(cluster.TryEdit(new NodeAddition(third), out string r3), r3);
        Assert.Contains(third, cluster.Nodes);
    }

    [Fact]
    public void AnEditTheRuntimeRefusesLeavesTheTextAndSaysWhy()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        string before = cluster.Text;

        ClusterEdit twice = new NodeAddition(Estate.Cluster.Nodes[0]);
        Assert.False(cluster.TryEdit(twice, out string refusal));
        Assert.Contains(Estate.Cluster.Nodes[0], refusal, StringComparison.Ordinal);
        Assert.False(cluster.TryEdit(
            new ValueAssignment(["service"], ["name"], "not toml"), out string notToml));
        Assert.NotEmpty(notToml);

        Assert.Equal(before, cluster.Text);
        Assert.False(cluster.Changed);
    }

    [Fact]
    public void ANodesOwnDocumentIsNeverOfferedForEditing()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        Assert.True(NodeSlice.TrySlice(
            cluster.Text,
            Estate.Cluster.Nodes[0],
            out IReadOnlyList<NodeSlice> slices,
            out string why),
            why);

        string node = _directory.Inside("node.xmip");
        File.WriteAllText(node, slices[0].Text);
        ClusterConfiguration opened = ClusterConfiguration.Open(node);

        Assert.False(opened.Editable);
        Assert.Contains("[nodes]", opened.Refusal, StringComparison.Ordinal);
        Assert.False(opened.TryEdit(new NodeAddition("x"), out string refusal));
        Assert.Equal(opened.Refusal, refusal);
    }

    [Fact]
    public void AClusterBegunHereIsEditableAndBecomesOneWhenItDeclaresANode()
    {
        ClusterConfiguration cluster =
            ClusterConfiguration.Open(_directory.Inside("new.xmip"));

        Assert.False(cluster.Exists);
        Assert.True(cluster.Editable, cluster.Refusal);
        Assert.True(cluster.TryEdit(
            new ValueAssignment(["service"], ["cluster_name"], $"\"{Estate.Cluster.Name}\""),
            out string r1), r1);
        Assert.True(cluster.Editable, cluster.Refusal);
        Assert.False(cluster.Views.IsCluster);

        Assert.True(
            cluster.TryEdit(new NodeAddition(Estate.Cluster.Nodes[0]), out string r2), r2);
        Assert.True(cluster.Views.IsCluster);

        Assert.True(cluster.TryWrite(_publisher, out string stale), stale);
        Assert.True(cluster.Exists);
        Assert.False(cluster.Changed);
        Assert.Equal(cluster.Text, File.ReadAllText(cluster.Path));
    }

    [Fact]
    public void ASaveRefusesAFileAnotherEditorChangedAndOverwritesNothing()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        Assert.True(cluster.TryEdit(
            new ValueAssignment(["service"], ["name"], "\"mine\""), out string edit), edit);
        string theirs = File.ReadAllText(cluster.Path) + "# saved by another editor\n";
        File.WriteAllText(cluster.Path, theirs);

        Assert.False(cluster.TryWrite(_publisher, out string refusal));
        Assert.Contains("changed on disk", refusal, StringComparison.Ordinal);
        Assert.Equal(theirs, File.ReadAllText(cluster.Path));
        Assert.True(cluster.Changed);

        // Opened again, it holds the other change, and saves over it.
        ClusterConfiguration again = ClusterConfiguration.Open(cluster.Path);
        Assert.Contains("another editor", again.Text, StringComparison.Ordinal);
        Assert.True(again.TryEdit(
            new ValueAssignment(["service"], ["name"], "\"mine\""), out string redo), redo);
        Assert.True(again.TryWrite(_publisher, out string none), none);
        Assert.Contains("another editor", File.ReadAllText(cluster.Path), StringComparison.Ordinal);
    }

    [Fact]
    public void AByteOrderMarkAnEditorLeftIsNotPartOfTheText()
    {
        string path = _directory.Inside("marked.xmip");
        File.WriteAllText(path, "# café\n", new System.Text.UTF8Encoding(true));

        Assert.Equal("# café\n", ClusterConfiguration.Open(path).Text);
    }

    [Fact]
    public void AFileThatAppearedSinceAnEmptyOpenIsNotOverwritten()
    {
        ClusterConfiguration cluster =
            ClusterConfiguration.Open(_directory.Inside("new.xmip"));
        Assert.True(cluster.TryEdit(
            new NodeAddition(Estate.Cluster.Nodes[0]), out string edit), edit);
        File.WriteAllText(cluster.Path, "# written elsewhere\n");

        Assert.False(cluster.TryWrite(_publisher, out _));
        Assert.Equal("# written elsewhere\n", File.ReadAllText(cluster.Path));
    }

    [Fact]
    public void ASaveLeavesNoTemporaryFileAndSavesAgainAfterItself()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);

        for (int save = 0; save < 2; save++)
        {
            Assert.True(cluster.TryEdit(
                new ValueAssignment(["service"], ["name"], $"\"save-{save}\""), out string e), e);
            Assert.True(cluster.TryWrite(_publisher, out string stale), stale);
        }

        Assert.Equal(
            ["cluster.xmip"], Directory.GetFiles(_directory.Path).Select(Path.GetFileName));
        Assert.Contains("save-1", File.ReadAllText(cluster.Path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OfTwoConcurrentSavesExactlyOneLandsAndTheOtherIsRefused()
    {
        string path = Estate.Written(_directory.Path).Path;

        for (int round = 0; round < 40; round++)
        {
            ClusterConfiguration[] editors =
                [ClusterConfiguration.Open(path), ClusterConfiguration.Open(path)];
            for (int editor = 0; editor < editors.Length; editor++)
            {
                Assert.True(editors[editor].TryEdit(
                    new ValueAssignment(["service"], ["name"], $"\"r{round}-e{editor}\""),
                    out string edit), edit);
            }

            using Barrier start = new(editors.Length);
            Task<(bool Saved, string Refusal)>[] saves = [.. editors.Select(cluster =>
                Task.Factory.StartNew(
                    () =>
                    {
                        start.SignalAndWait();
                        bool saved = cluster.TryWrite(_publisher, out string refusal);
                        return (saved, refusal);
                    },
                    CancellationToken.None,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default))];
            (bool Saved, string Refusal)[] answers = await Task.WhenAll(saves);
            Assert.Single(answers, answer => answer.Saved);
            string refused = answers.Single(answer => !answer.Saved).Refusal;
            Assert.Contains("nothing was saved", refused, StringComparison.Ordinal);

            ClusterConfiguration winner = editors[Array.FindIndex(answers, a => a.Saved)];
            Assert.Equal(
                winner.Text,
                await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        }

        Assert.Equal(
            ["cluster.xmip"], Directory.GetFiles(_directory.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void ASaveIsRefusedInWordsWhileAnotherSaveHoldsTheFile()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        string before = File.ReadAllText(cluster.Path);
        Assert.True(cluster.TryEdit(
            new ValueAssignment(["service"], ["name"], "\"mine\""), out string edit), edit);

        using (new FileStream(
            $"{cluster.Path}.lock", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            bufferSize: 1, FileOptions.DeleteOnClose))
        {
            Assert.False(cluster.TryWrite(_publisher, out string refusal));
            Assert.Contains("another save of cluster.xmip is under way", refusal,
                StringComparison.Ordinal);
            Assert.Equal(before, File.ReadAllText(cluster.Path));
            Assert.True(cluster.Changed);
        }

        Assert.True(cluster.TryWrite(_publisher, out string none), none);
        Assert.Contains("mine", File.ReadAllText(cluster.Path), StringComparison.Ordinal);
    }

    [Fact]
    public void ALockTheSystemRefusedIsHeldThoughItsHolderClosedAndItsFileIsGone()
    {
        // 2026-12-02: Linux refuses a held lock with flock's EWOULDBLOCK, which
        // .NET reports as the errno, 11, so a save read the lock file's
        // existence instead, and where the holder deleted it as it closed in
        // between, the save was thrown rather than refused: one run of
        // OfTwoConcurrentSavesExactlyOneLandsAndTheOtherIsRefused failed so
        // under a whole run's load on the Linux test computer.
        string path = Path.Combine(_directory.Path, "cluster.xmip");
        string held = $"{path}.lock";
        IOException refused;

        using (new FileStream(
            held, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            bufferSize: 1, FileOptions.DeleteOnClose))
        {
            refused = Assert.ThrowsAny<IOException>(() =>
            {
                using FileStream second = new(
                    held, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
                    bufferSize: 1, FileOptions.DeleteOnClose);
            });
        }

        Assert.False(File.Exists(held));
        Assert.True(ClusterConfiguration.Held(refused, path), refused.ToString());
        Assert.False(ClusterConfiguration.Held(new IOException("the disk is full"), path));
    }

    public void Dispose()
    {
        _publisher.Dispose();
        _directory.Dispose();
    }
}
