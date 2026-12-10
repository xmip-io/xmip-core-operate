using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// One act on a cluster's <c>cluster.xmip</c>, as <c>xmip_cluster_edit_v1</c>
/// takes it (<c>xmip_operate.h</c> section 10; <c>configure::view_edit</c>):
/// the header's JSON, written once here for every .NET surface. Whether the
/// edit is good, and the text it leaves, are the runtime's answer — a value
/// is TOML as the file writes it, and an edit that would leave a node unable
/// to read its slice is refused in the runtime's words. The header's acts
/// are Xmip's own and fixed, so the hierarchy is closed: no assembly adds
/// one, and a switch over it names every act. Each act sits beside it,
/// named for what it makes: <see cref="ValueAssignment"/>,
/// <see cref="ValueRemoval"/>, <see cref="EntryAddition"/>,
/// <see cref="ElementAddition"/>, <see cref="EntryRemoval"/>,
/// <see cref="EntryRenaming"/> and <see cref="NodeAddition"/>.
/// </summary>
public closed record ClusterEdit
{
    /// <summary>The edit as the header's JSON.</summary>
    public abstract string ToJson();

    /// <summary>Make the edit to <paramref name="cluster"/> through the
    /// runtime. True with the edited text in <paramref name="edited"/>; false
    /// with the refusal, one sentence, in <paramref name="refusal"/>.</summary>
    public bool TryApply(
        string cluster,
        [NotNullWhen(true)] out string? edited,
        [NotNullWhen(false)] out string? refusal)
    {
        if (!RuntimeLibrary.TryGetDesign(out RuntimeDesign? design, out refusal))
        {
            edited = null;
            return false;
        }

        return design.TryEdit(cluster, ToJson(), out edited, out refusal);
    }

    // {"<act>":{...}}, through the one writer (JsonText). Its default encoder
    // is the one the reflection serializer used, so the bytes are the same.
    private protected static string Json(string act, Action<Utf8JsonWriter> body)
    {
        return JsonText.Document(writer =>
        {
            writer.WriteStartObject(act);
            body(writer);
            writer.WriteEndObject();
        });
    }

    // "values": [{"key": [...], "value": "..."}], what an entry or an element
    // holds.
    private protected static void Fields(
        Utf8JsonWriter writer, IReadOnlyList<ArtifactField> values)
    {
        writer.WriteStartArray("values");

        foreach (ArtifactField given in values)
        {
            writer.WriteStartObject();
            writer.WriteStrings("key", given.Key);
            writer.WriteString("value", given.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }
}

/// <summary>A value written: <paramref name="Value"/>, TOML, at
/// <paramref name="Key"/> in the table at <paramref name="Section"/>.</summary>
public sealed record ValueAssignment(
    IReadOnlyList<string> Section, IReadOnlyList<string> Key, string Value) : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("set", writer =>
        {
            writer.WriteStrings("section", Section);
            writer.WriteStrings("key", Key);
            writer.WriteString("value", Value);
        });
    }
}

/// <summary>A value removed: the one at <paramref name="Key"/> in the table at
/// <paramref name="Section"/>.</summary>
public sealed record ValueRemoval(IReadOnlyList<string> Section, IReadOnlyList<string> Key)
    : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("remove", writer =>
        {
            writer.WriteStrings("section", Section);
            writer.WriteStrings("key", Key);
        });
    }
}

/// <summary>An entry added: one named <paramref name="Name"/> to the list at
/// <paramref name="Section"/>, its last key the list, with
/// <paramref name="Values"/>: what the entry must hold to read, which the
/// runtime names where it is missing.</summary>
public sealed record EntryAddition(
    IReadOnlyList<string> Section, string Name, IReadOnlyList<ArtifactField>? Values = null)
    : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("add-entry", writer =>
        {
            writer.WriteStrings("section", Section);
            writer.WriteString("name", Name);
            Fields(writer, Values ?? []);
        });
    }
}

/// <summary>An element appended: to the array at <paramref name="Key"/> of the
/// table at <paramref name="Section"/>, one element of
/// <paramref name="Values"/>, each TOML: a Party's identity, say (ADR-0064,
/// amendment 2026-10-22).</summary>
public sealed record ElementAddition(
    IReadOnlyList<string> Section, IReadOnlyList<string> Key,
    IReadOnlyList<ArtifactField> Values) : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("add-element", writer =>
        {
            writer.WriteStrings("section", Section);
            writer.WriteStrings("key", Key);
            Fields(writer, Values);
        });
    }
}

/// <summary>A table removed: the one at <paramref name="Section"/>, an entry
/// of a list or a node. Refused while anything in the file names it, saying
/// what does, unless <paramref name="References"/>, which removes what names
/// it with it (ADR-0064, amendment 2026-10-13).</summary>
public sealed record EntryRemoval(IReadOnlyList<string> Section, bool References = false)
    : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("remove-entry", writer =>
        {
            writer.WriteStrings("section", Section);
            writer.WriteBoolean("references", References);
        });
    }
}

/// <summary>An entry or node renamed: the one at <paramref name="Section"/> to
/// <paramref name="Name"/>, and every name in the file that stands for
/// it.</summary>
public sealed record EntryRenaming(IReadOnlyList<string> Section, string Name) : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("rename", writer =>
        {
            writer.WriteStrings("section", Section);
            writer.WriteString("name", Name);
        });
    }
}

/// <summary>A node declared, <c>[nodes.&lt;name&gt;]</c>.</summary>
public sealed record NodeAddition(string Name) : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("add-node", writer => writer.WriteString("name", Name));
    }
}
