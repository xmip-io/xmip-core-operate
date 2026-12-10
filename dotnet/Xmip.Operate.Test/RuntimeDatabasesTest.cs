namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeDatabases"/> crosses section 20 to the runtime this
/// estate built and back (open problem 41; ADR-0015, amendment 2026-10-20).
/// Until the first release the schema is version 1, so there is no upgrade
/// to write: the runtime refuses one in words, and a server Xmip Storage
/// keeps no database on likewise. What an upgrade writes is
/// <c>xmip-core-persist</c>'s and tested there; these prove the crossing.
/// </summary>
public sealed class RuntimeDatabasesTest
{
    [Theory]
    [InlineData("postgresql")]
    [InlineData("mssql")]
    [InlineData("mariadb")]
    public void AnUpgradeToTheFirstReleaseIsNoneAndIsRefusedInWords(string server)
    {
        Assert.False(RuntimeRulesTest.Databases.TryUpgrade(
            server, 1, 0, out DatabaseUpgrade? upgrade, out string? refusal));
        Assert.Null(upgrade);
        Assert.Contains("is none", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public void AServerXmipStorageKeepsNoDatabaseOnIsRefusedNamingTheOnesItDoes()
    {
        Assert.False(RuntimeRulesTest.Databases.TryUpgrade(
            "rocksdb", 1, 2, out _, out string? refusal));
        Assert.Contains("postgresql, mssql, mariadb", refusal, StringComparison.Ordinal);
    }
}
