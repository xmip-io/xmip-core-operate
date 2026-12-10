namespace Xmip.Surface;

/// <summary>One row of an opened Report's second level: its
/// <paramref name="Name"/> — a requirement, a Party — its
/// <paramref name="Detail"/> — a citation, when a certificate ends — and its
/// <paramref name="State"/>, the runtime's words.</summary>
public sealed record ReportRow(string Name, string Detail, string State);
