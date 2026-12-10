namespace Xmip.Surface;

/// <summary>What a Quest's Report is opened for: the parameter's
/// <paramref name="Name"/> — <c>regulation</c> — and its
/// <paramref name="Choices"/> — <c>GDPR</c>, <c>PDL</c>, <c>CLOUD Act</c>,
/// <c>e-Evidence</c>, <c>Data Act</c>, <c>AI Act</c> — as the runtime lists
/// them.</summary>
public sealed record ReportParameter(string Name, IReadOnlyList<string> Choices);
