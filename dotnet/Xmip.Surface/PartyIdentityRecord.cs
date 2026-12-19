namespace Xmip.Surface;

/// <summary>A central identity and its secret reference; never secret material.</summary>
public sealed record PartyIdentityRecord(
    string Mechanism, string Purpose, string Value, string? Secret);
