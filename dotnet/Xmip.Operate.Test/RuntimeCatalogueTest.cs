using System.Text.Json;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeCatalogue"/> crosses section 12 of <c>xmip_operate.h</c>
/// to the runtime this estate built. The declarations and their reading are
/// tested in Rust, where they are written (<c>xmip-core</c>'s
/// <c>settings</c> and each technology's own test); these prove the
/// crossing: the answer whole and in the header's shape, and a refusal
/// carried as the runtime's sentence.
/// </summary>
public sealed class RuntimeCatalogueTest
{
    [Fact]
    public void TheCatalogueComesBackAsTheHeadersJson()
    {
        Assert.True(
            RuntimeRulesTest.Catalogue.TryRead(null, out string? answer, out string? refusal),
            refusal);

        using JsonDocument document = JsonDocument.Parse(answer);

        Assert.Equal(
            JsonValueKind.Array,
            document.RootElement.GetProperty("technologies").ValueKind);
    }

    [Fact]
    public void ATechnologyTheRuntimeDoesNotCarryIsRefusedByName()
    {
        const string Nowhere = "xmip-core-transport-nowhere";

        Assert.False(RuntimeRulesTest.Catalogue.TryRead(Nowhere, out _, out string? refusal));
        Assert.Contains(Nowhere, refusal, StringComparison.Ordinal);
    }
}
