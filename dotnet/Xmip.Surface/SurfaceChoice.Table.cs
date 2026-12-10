using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Xmip.Surface;

/// <summary>The host's configuration as the runtime reads it when it decides
/// a surface.</summary>
public static partial class SurfaceChoice
{
    // The host's [Xmip] table as the runtime takes one, JSON: IConfiguration
    // is .NET's, and reads a document, a line and the environment alike; the
    // runtime decides over what it read.
    internal static string TableOf(IConfiguration document)
    {
        IConfigurationSection table = document.GetSection(Table);

        return JsonText.Value(writer =>
        {
            if (!Written(writer, table, name: null))
            {
                writer.WriteStartObject();
                writer.WriteEndObject();
            }
        });
    }

    // One section as the runtime takes it, as the member `name` where it is
    // one: its value; an array where its keys are 0, 1, …, as IConfiguration
    // lays out TOML's; else a table. False where it holds nothing, and then
    // nothing is written.
    private static bool Written(Utf8JsonWriter writer, IConfigurationSection section, string? name)
    {
        IConfigurationSection[] children = [.. section.GetChildren()];

        if (children.Length == 0)
        {
            if (section.Value is not { } value)
            {
                return false;
            }

            if (name is null)
            {
                writer.WriteStringValue(value);
            }
            else
            {
                writer.WriteString(name, value);
            }

            return true;
        }

        if (name is not null)
        {
            writer.WritePropertyName(name);
        }

        if (children.All(child => int.TryParse(
            child.Key, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
        {
            writer.WriteStartArray();

            foreach (IConfigurationSection child in children.OrderBy(
                child => int.Parse(child.Key, CultureInfo.InvariantCulture)))
            {
                _ = Written(writer, child, name: null);
            }

            writer.WriteEndArray();
            return true;
        }

        writer.WriteStartObject();

        foreach (IConfigurationSection child in children)
        {
            _ = Written(writer, child, child.Key);
        }

        writer.WriteEndObject();
        return true;
    }
}
