namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeProcesses"/> crosses section 13 of <c>xmip_operate.h</c>
/// to the runtime this estate built. The declaration, its file, its reading
/// and its removal are tested in Rust, where they are written
/// (<c>xmip-core-runtime</c>); these prove the crossing: a declaration made
/// from .NET is read back whole and taken away, and a refusal is carried as
/// the runtime's sentence.
/// </summary>
public sealed class RuntimeProcessesTest
{
    [Fact]
    public void ADeclarationMadeFromDotNetIsReadBackWhole()
    {
        RuntimeProcesses processes = RuntimeRulesTest.Processes;
        string location = TestCluster.Read().Scope;

        Assert.True(
            processes.TryDeclare(
                "xmip-operate-test",
                location,
                "test",
                [new("stress", "normal")],
                out string? file,
                out string? refusal),
            refusal);

        try
        {
            ProcessDeclarations read = processes.Read(Path.GetDirectoryName(file));
            ProcessStanding standing = Assert.Single(
                read.Processes, process => process.File == file);

            Assert.Equal("xmip-operate-test", standing.Name);
            Assert.Equal(location, standing.Location);
            Assert.Equal("test", standing.Purpose);
            Assert.Equal(Environment.ProcessId, standing.Pid);
            Assert.Equal("normal", standing.Said["stress"]);
        }
        finally
        {
            Assert.True(processes.TryUndeclare(file, out refusal), refusal);
        }

        Assert.False(File.Exists(file), "taken away through the runtime");
    }

    [Fact]
    public void AFileThatIsNoDeclarationsIsRefusedInTheRuntimesWordsAndKept()
    {
        using TestFolder folder = new("operate-stranger");
        string stranger = folder.Inside("other.toml");
        File.WriteAllText(stranger, "kept");

        Assert.False(RuntimeRulesTest.Processes.TryUndeclare(stranger, out string? refusal));
        Assert.StartsWith("REFUSED", refusal, StringComparison.Ordinal);
        Assert.True(File.Exists(stranger), "not a declaration's, so left where it is");
    }

    [Fact]
    public void APurposeThatIsNoWordIsTheCallersDefectInTheRuntimesWords()
    {
        ArgumentException refused = Assert.Throws<ArgumentException>(
            () => RuntimeRulesTest.Processes.TryDeclare(
                "xmip-operate-test", string.Empty, "production", null, out _, out _));
        Assert.StartsWith("REFUSED", refused.Message, StringComparison.Ordinal);
        Assert.Equal("purpose", refused.ParamName);
    }
}
