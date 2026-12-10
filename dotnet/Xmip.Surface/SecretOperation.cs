namespace Xmip.Surface;

/// <summary>
/// What came of setting the secret <paramref name="Name"/> through the node
/// at <paramref name="Node"/>: whether it was set, and what was said — never
/// its value.
/// </summary>
public sealed record SecretOperation(string Node, string Name, bool Applied, string Result)
{
    /// <summary>The act's word, as the node's audit records it.</summary>
    public const string Act = "set";

    /// <summary>Not set, with why.</summary>
    public static SecretOperation Declined(string node, string name, string why)
    {
        return new SecretOperation(node, name, false, why);
    }
}
