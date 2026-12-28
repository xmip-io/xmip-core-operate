using System.Text.Json;
using System.Text.Json.Nodes;
using Xmip.Abi.Module;

namespace Xmip.Operate.Test;

/// <summary>
/// <see cref="RuntimeDocuments"/> crosses section 27 of
/// <c>xmip_operate.h</c> to the runtime this estate built. Reading, writing
/// and setting are tested in Rust, where they are written
/// (<c>xmip-core-configure</c>); these prove the crossing: each answer whole
/// and in the header's shape, and a refusal carried as the reader's
/// sentence.
/// </summary>
public sealed class RuntimeDocumentsTest
{
    private const string Document = "# kept\n[Xmip]\nSurface = \"local\" # trails\n";

    [Fact]
    public void ADocumentComesBackAsTheHeadersJson()
    {
        Assert.True(
            RuntimeRulesTest.Rules.Documents.TryRead(
                Document, out string? answer, out string? refusal),
            refusal);

        using JsonDocument read = JsonDocument.Parse(answer);

        Assert.Equal(
            "local", read.RootElement.GetProperty("Xmip").GetProperty("Surface").GetString());
    }

    [Fact]
    public void JsonIsWrittenAsTomlThatReadsBack()
    {
        const string Json = """{"top":{"word":"said"},"outer":{"inner":{"flag":true}}}""";

        Assert.True(
            RuntimeRulesTest.Rules.Documents.TryWrite(Json, out string? text, out string? refusal),
            refusal);
        Assert.Contains("[outer.inner]", text, StringComparison.Ordinal);
        Assert.True(
            RuntimeRulesTest.Rules.Documents.TryRead(text, out string? back, out refusal), refusal);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Json), JsonNode.Parse(back)), back);
    }

    [Fact]
    public void AFileIsKeptWholeWhereItIsStillAllowedAndLeftAsItWasWhereNot()
    {
        using TestFolder folder = new("operate-kept");
        string path = folder.Inside("cluster.xmip");
        RuntimeDocuments documents = RuntimeRulesTest.Rules.Documents;
        Assert.Equal(
            XmipStatus.Ok, documents.Keep(path, "first"u8, () => true, out string said));
        Assert.Empty(said);
        Assert.Equal(
            XmipStatus.Auth, documents.Keep(path, "second"u8, () => false, out said));
        Assert.Contains(path, said, StringComparison.Ordinal);
        Assert.Equal(
            XmipStatus.Auth,
            documents.Keep(
                path, "second"u8, () => throw new InvalidOperationException(), out said));
        Assert.Equal("first", File.ReadAllText(path));
        Assert.Equal(
            XmipStatus.Io,
            documents.Keep(Path.Combine(path, "inside"), [], () => true, out said));
        Assert.NotEmpty(said);
        Assert.Single(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void OneKeyIsSetAndTheRestStaysAsWritten()
    {
        Assert.True(
            RuntimeRulesTest.Rules.Documents.TrySet(
                Document,
                ["Xmip"],
                "Surface",
                JsonValue.Create("remote"),
                out string? set,
                out string? refusal),
            refusal);

        Assert.Equal(Document.Replace("local", "remote", StringComparison.Ordinal), set);
    }

    [Fact]
    public void TextThatIsNotTomlIsRefusedInTheReadersWords()
    {
        Assert.False(
            RuntimeRulesTest.Rules.Documents.TryRead("[Xmip", out _, out string? refusal));
        Assert.StartsWith("configuration parse failed", refusal, StringComparison.Ordinal);
    }
}
