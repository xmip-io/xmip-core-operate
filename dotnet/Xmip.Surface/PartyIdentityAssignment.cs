namespace Xmip.Surface;

/// <summary>A typed edit of one central Party identity through the runtime.</summary>
public sealed record PartyIdentityAssignment(
    string Party, string Mechanism, string Purpose, string Value, string? Secret, int? Index = null)
    : ClusterEdit
{
    /// <inheritdoc />
    public override string ToJson()
    {
        return Json("party-identity", writer =>
        {
            writer.WriteString("party", Party);
            writer.WriteString("mechanism", Mechanism);
            writer.WriteString("purpose", Purpose);
            writer.WriteString("value", Value);
            if (!string.IsNullOrWhiteSpace(Secret))
            {
                writer.WriteString("secret", Secret);
            }
            if (Index is { } index)
            {
                writer.WriteNumber("index", index);
            }
        });
    }
}
