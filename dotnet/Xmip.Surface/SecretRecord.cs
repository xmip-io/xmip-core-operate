using System.Text.Json;

namespace Xmip.Surface;

/// <summary>
/// A secret a node's Xmip Storage keeps, as a surface lists it: its name,
/// its kind — password, key or certificate — and when and by whom it was
/// last set (ADR-0019, amendment 2026-10-29). Never its value: no surface
/// reads a secret's value back out.
/// </summary>
public sealed record SecretRecord(string Name, string Kind, DateTimeOffset Set, string SetBy)
{
    /// <summary>The kinds a secret is, in the runtime's words
    /// (<c>xcore::SecretKind</c>).</summary>
    public static IReadOnlyList<string> Kinds { get; } = ["password", "key", "certificate"];

    /// <summary>The secrets a listing the runtime wrote holds:
    /// <c>{"secrets":[{"name","kind","set_unix_nanos","set_by"}]}</c>.</summary>
    public static IReadOnlyList<SecretRecord> Listed(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        SecretsAnswer? listing =
            JsonSerializer.Deserialize(json, SurfaceJson.Default.SecretsAnswer);

        return
        [
            .. (listing?.Secrets ?? []).OfType<SecretAnswer>().Select(secret => new SecretRecord(
                secret.Name ?? string.Empty,
                secret.Kind ?? string.Empty,
                DateTimeOffset.UnixEpoch.AddTicks((long)(secret.SetUnixNanos / 100)),
                secret.SetBy ?? string.Empty)),
        ];
    }

    // A secrets listing as the runtime writes it.
    internal sealed record SecretsAnswer(SecretAnswer?[]? Secrets);

    internal sealed record SecretAnswer(
        string? Name, string? Kind, ulong SetUnixNanos, string? SetBy);
}
