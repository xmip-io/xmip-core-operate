using System.Text.Json.Nodes;

namespace Xmip.Operate.Test;

/// <summary>
/// Text that does not read — TOML or JSON broken off — is an expected
/// outcome at every call through <c>RuntimeDesign.TryCall</c>: the runtime
/// answers <c>XMIP_E_MALFORMED</c> with the reader's sentence (sections 10
/// and 27 of <c>xmip_operate.h</c>), as it answers <c>XMIP_E_INVALID</c> for
/// text that reads but is refused, and the binding says false with that
/// sentence, never throws. Only <c>XMIP_E_INTERNAL</c>, a defect, throws.
/// A document read is <c>RuntimeDocumentsTest</c>'s; a database write is
/// handed JSON the binding builds, which always reads; an authority's name
/// is read from no TOML, so it never answers MALFORMED.
/// </summary>
public sealed class TextThatDoesNotReadTest
{
    // A table header never closed: no TOML reader reads past it.
    private const string Toml = "[Xmip";

    // An object broken off after its first key: no JSON reader reads it.
    private const string Json = """{"set":""";

    [Fact]
    public void ClusterTextThatDoesNotReadHasNoViews()
    {
        Assert.False(Design().TryViews(Toml, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void AFilterThatDoesNotReadHasNoStructure()
    {
        Assert.False(Design().TryFilterStructure("((", out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void AStructureThatDoesNotReadHasNoFilterText()
    {
        Assert.False(Design().TryFilterText(Json, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void AnEditThatDoesNotReadIsRefused()
    {
        Assert.False(Design().TryEdit(
            "[service]\nname = \"xmip\"\n", Json, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void ClusterTextThatDoesNotReadHasNoSlices()
    {
        Assert.False(Design().TrySlices(Toml, null, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void ClusterTextThatDoesNotReadHasNoSignedSlice()
    {
        // The authority's folder is named, so nothing is kept beyond it.
        using TestFolder place = new("operate-unread-slice");

        Assert.False(Design().TrySignedSlice(
            Toml, "receiver", null, place.Path, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void JsonThatDoesNotReadIsNotWritten()
    {
        Assert.False(RuntimeRulesTest.Rules.Documents.TryWrite(Json, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void NothingIsSetInADocumentThatDoesNotRead()
    {
        Assert.False(RuntimeRulesTest.Rules.Documents.TrySet(
            Toml, ["Xmip"], "Surface", JsonValue.Create("local"), out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void ASurfaceAskedInJsonThatDoesNotReadIsNotDecided()
    {
        Assert.False(RuntimeRulesTest.Rules.Surfaces.TryDecided(
            Json, "{}", out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void FilesAskedInJsonThatDoesNotReadAreNotNamed()
    {
        Assert.False(RuntimeRulesTest.Rules.Surfaces.TryNamed(Json, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void ATableThatDoesNotReadNamesNoFiles()
    {
        Assert.False(RuntimeRulesTest.Rules.Surfaces.TryNamed(
            "{}", Json, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    [Fact]
    public void ConfigurationThatDoesNotReadIsNotSigned()
    {
        Assert.False(RuntimeRulesTest.Rules.Certificates.TrySignFile(
            "receiver", Toml, null, out _, out string? refusal));
        Assert.NotEmpty(refusal);
    }

    private static RuntimeDesign Design()
    {
        RuntimeDesign? design = RuntimeRulesTest.Design;
        Assert.NotNull(design);
        return design;
    }
}
