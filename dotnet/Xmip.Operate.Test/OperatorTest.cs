namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="Operator.TryLoad"/> answers false with a reason rather than
/// throwing. A surface that cannot reach a node shows that reason; an
/// exception would show a stack.
/// </summary>
public sealed class OperatorTest
{
    [Fact]
    public void LoadingAMissingPathAnswersFalseWithTheReason()
    {
        using TestFolder folder = new("operate-missing");
        string missing = folder.Inside("no-such-xmip-runtime.dll");

        bool loaded = Operator.TryLoad(missing, out Operator? runtime, out string? reason);
        runtime?.Dispose();

        Assert.False(loaded);
        Assert.Contains(missing, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadingAFileThatIsNotALibraryAnswersFalseWithTheReason()
    {
        using TestFolder folder = new("operate-bogus");
        string bogus = folder.Inside("bogus.dll");

        File.WriteAllText(bogus, "not a library");

        bool loaded = Operator.TryLoad(bogus, out Operator? runtime, out string? reason);
        runtime?.Dispose();

        Assert.False(loaded);
        Assert.Contains("could not be loaded", reason, StringComparison.Ordinal);
        Assert.True(File.Exists(bogus), "the caller's file is kept after refusing it");
    }
}
