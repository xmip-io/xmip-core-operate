
namespace Xmip.Surface.Test;

/// <summary>
/// The desktop's acts on the cluster's <c>cluster.xmip</c> are the operator's
/// and are audited (ADR-0062): a save, each node's slice and ship, a refused
/// edit, a plan. Each is read back here from the audit directory the
/// desktop was told, as the audit capability wrote it.
/// </summary>
public sealed class RuntimeCommandsTest : IDisposable
{
    private readonly RoleContext _publisher =
        new(Role.Developer, RoleAssignment.ProcessCaller()) { Isolated = true };
    private readonly TestFolder _directory = new("runtime-commands");

    private string AuditDirectory => _directory.Inside("audit");

    private RuntimeCommands Commands(string clusterPath, string? node)
    {
        return new RuntimeCommands(
            Estate.Library(),
            new ProgramAudit("xmip-operations", AuditDirectory),
            new SliceDelivery(
                clusterPath, _directory.Inside("slices"), node, _directory.Inside("kept")));
    }

    private string Audited()
    {
        return File.ReadAllText(Path.Combine(AuditDirectory, "audit.toml"));
    }

    [Fact]
    public void ASaveWritesTheFileSlicesEachNodeAndAuditsEveryStep()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        string here = Estate.Cluster.Nodes[0];
        Assert.True(cluster.TryEdit(
            new ValueAssignment(["service"], ["name"], "\"xmip-saved\""), out string edit), edit);

        using RuntimeCommands commands = Commands(cluster.Path, here);
        ClusterSave saved = commands.Save(cluster, _publisher);

        Assert.True(saved.Saved, saved.Said);
        Assert.False(cluster.Changed);
        Assert.Contains("xmip-saved", File.ReadAllText(cluster.Path), StringComparison.Ordinal);
        Assert.Equal(cluster.Nodes, saved.Nodes.Select(node => node.Node));
        Assert.IsType<SliceShipped>(saved.Nodes[0].Outcome.Value);
        Assert.IsType<SliceNotShipped>(saved.Nodes[1].Outcome.Value);

        string audit = Audited();
        Assert.Contains("save cluster configuration", audit, StringComparison.Ordinal);
        Assert.Contains("\"slice\"", audit, StringComparison.Ordinal);
        Assert.Contains("\"ship\"", audit, StringComparison.Ordinal);
        Assert.Contains("\"validate\"", audit, StringComparison.Ordinal);
    }

    [Fact]
    public void ANodesOwnDocumentIsNotSavedAndTheRefusalIsAudited()
    {
        ClusterConfiguration cluster =
            ClusterConfiguration.Open(_directory.Inside("new.xmip"));
        Assert.True(cluster.TryEdit(
            new ValueAssignment(["service"], ["name"], "\"xmip\""), out string edit), edit);

        using RuntimeCommands commands = Commands(cluster.Path, null);
        ClusterSave saved = commands.Save(cluster, _publisher);

        Assert.False(saved.Saved);
        Assert.Empty(saved.Nodes);
        Assert.False(File.Exists(cluster.Path));
        Assert.Contains("save cluster configuration", Audited(), StringComparison.Ordinal);
    }

    [Fact]
    public void ARefusedEditIsAuditedWithTheRuntimesSentence()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        ClusterEdit twice = new NodeAddition(Estate.Cluster.Nodes[0]);
        Assert.False(cluster.TryEdit(twice, out string refusal));

        using RuntimeCommands commands = Commands(cluster.Path, null);
        commands.Refused(twice, cluster.Path, refusal);

        string audit = Audited();
        Assert.Contains("edit cluster configuration", audit, StringComparison.Ordinal);
        Assert.Contains(Estate.Cluster.Nodes[0], audit, StringComparison.Ordinal);
    }

    [Fact]
    public void TheNodeConfiguredHereIsPlannedFromItsSliceAndSaidNotToRun()
    {
        string here = Estate.Cluster.Nodes[0];
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        using RuntimeCommands commands = Commands(cluster.Path, here);

        ConfigurationVerdict planned = commands.PlanNode(_publisher);

        // Planned from the slice, whatever the runtime then says of it, and
        // never said to have started: xmip_start_v1 runs nothing.
        Assert.Equal(commands.Delivery.PathOf(here), planned.Path);
        Assert.True(File.Exists(planned.Path));
        Assert.DoesNotContain("started", planned.Said, StringComparison.Ordinal);
        Assert.Contains("plan node", Audited(), StringComparison.Ordinal);
    }

    [Fact]
    public void ADesktopNamingNoNodePlansNone()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);

        using RuntimeCommands commands = Commands(cluster.Path, null);
        ConfigurationVerdict refused = commands.PlanNode(_publisher);

        Assert.False(refused.Ok);
        Assert.Contains("names no Node", refused.Said, StringComparison.Ordinal);
    }

    [Fact]
    public void ASaveOverAnotherEditorsChangeIsRefusedStaleAndAudited()
    {
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        Assert.True(cluster.TryEdit(
            new ValueAssignment(["service"], ["name"], "\"mine\""), out string edit), edit);
        File.AppendAllText(cluster.Path, "# theirs\n");

        using RuntimeCommands commands = Commands(cluster.Path, null);
        ClusterSave saved = commands.Save(cluster, _publisher);

        Assert.False(saved.Saved);
        Assert.True(saved.Stale);
        Assert.Empty(saved.Nodes);
        Assert.Contains("changed on disk", saved.Said, StringComparison.Ordinal);
        Assert.Contains("# theirs", File.ReadAllText(cluster.Path), StringComparison.Ordinal);
        Assert.Contains("save cluster configuration", Audited(), StringComparison.Ordinal);
    }

    [Fact]
    public void APlanWhileASaveHoldsTheFileDeliversNothingAndIsRefused()
    {
        string here = Estate.Cluster.Nodes[0];
        ClusterConfiguration cluster = Estate.Written(_directory.Path);
        using RuntimeCommands commands = Commands(cluster.Path, here);

        using (new FileStream(
            $"{cluster.Path}.lock", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            bufferSize: 1, FileOptions.DeleteOnClose))
        {
            ConfigurationVerdict refused = commands.PlanNode(_publisher);

            Assert.False(refused.Ok);
            Assert.StartsWith("REFUSED:", refused.Said, StringComparison.Ordinal);
            Assert.False(File.Exists(commands.Delivery.PathOf(here)));
        }
    }

    public void Dispose()
    {
        _publisher.Dispose();
        _directory.Dispose();
    }
}
