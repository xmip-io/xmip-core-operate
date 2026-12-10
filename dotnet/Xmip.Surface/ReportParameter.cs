namespace Xmip.Surface;

/// <summary>What a Quest's Report is opened for: the parameter's
/// <paramref name="Name"/> — <c>regulation</c> — and its
/// <paramref name="Choices"/> — <c>GDPR</c>, <c>PDL</c>, <c>CLOUD Act</c>,
/// <c>NIS2</c>, <c>KSF</c> and every other regulation, each a module of its
/// own — as the runtime lists them.</summary>
public sealed record ReportParameter(string Name, IReadOnlyList<string> Choices);
