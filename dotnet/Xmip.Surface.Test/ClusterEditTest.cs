using System.Text.Json;

namespace Xmip.Surface.Test;

/// <summary>
/// <see cref="ClusterEdit"/> writes the header's JSON by hand, so the
/// executable can publish ahead-of-time. Each edit's text is the one the
/// reflection-based serializer wrote for it before, byte for byte, escaping
/// included: here, where nothing is published ahead-of-time, the serializer
/// is the measure.
/// </summary>
public sealed class ClusterEditTest
{
    // Quotes, a backslash, markup and a word beyond ASCII: what the encoder
    // escapes is where two writers would differ first.
    private const string Awkward = "\"<a & 'b'>\\ + café ✓";

    private static readonly string[] s_section = ["locations", Awkward];
    private static readonly string[] s_key = ["address", "port"];

    private static readonly ArtifactField[] s_values =
    [
        new(["path"], "'/in'", "string"),
        new(["mode", Awkward], Awkward, "string"),
    ];

    [Fact]
    public void SetIsTheSerializersText()
    {
        Same(
            new { set = new { section = s_section, key = s_key, value = Awkward } },
            new ValueAssignment(s_section, s_key, Awkward));
    }

    [Fact]
    public void RemoveIsTheSerializersText()
    {
        Same(
            new { remove = new { section = s_section, key = s_key } },
            new ValueRemoval(s_section, s_key));
    }

    [Fact]
    public void AddEntryIsTheSerializersTextWithValuesAndWithout()
    {
        Same(
            new Dictionary<string, object>
            {
                ["add-entry"] = new
                {
                    section = s_section,
                    name = Awkward,
                    values = Fields(s_values),
                },
            },
            new EntryAddition(s_section, Awkward, s_values));
        Same(
            new Dictionary<string, object>
            {
                ["add-entry"] = new { section = s_section, name = "n", values = Fields([]) },
            },
            new EntryAddition(s_section, "n"));
    }

    [Fact]
    public void AddElementIsTheSerializersText()
    {
        Same(
            new Dictionary<string, object>
            {
                ["add-element"] = new
                {
                    section = s_section,
                    key = s_key,
                    values = Fields(s_values),
                },
            },
            new ElementAddition(s_section, s_key, s_values));
    }

    [Fact]
    public void RemoveEntryIsTheSerializersTextEitherWay()
    {
        foreach (bool references in new[] { false, true })
        {
            Same(
                new Dictionary<string, object>
                {
                    ["remove-entry"] = new { section = s_section, references },
                },
                new EntryRemoval(s_section, references));
        }
    }

    [Fact]
    public void RenameAndAddNodeAreTheSerializersText()
    {
        Same(
            new { rename = new { section = s_section, name = Awkward } },
            new EntryRenaming(s_section, Awkward));
        Same(
            new Dictionary<string, object> { ["add-node"] = new { name = Awkward } },
            new NodeAddition(Awkward));
    }

    private static object[] Fields(IEnumerable<ArtifactField> values)
    {
        return [.. values.Select(given => new { key = given.Key, value = given.Value })];
    }

    private static void Same(object expected, ClusterEdit edit)
    {
        Assert.Equal(JsonSerializer.Serialize(expected), edit.ToJson());
    }
}
