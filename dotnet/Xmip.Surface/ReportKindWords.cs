using Xmip.Abi.Operate;

namespace Xmip.Surface;

/// <summary>One kind of Report and the words a surface shows it by, the
/// runtime's: its <paramref name="Word"/> (<c>existing-data</c>,
/// <c>quest</c>), its <paramref name="Name"/> (<c>Report</c>, <c>Probing
/// report</c>) and its <paramref name="Meaning"/>.</summary>
public sealed record ReportKindWords(ReportKind Kind, string Word, string Name, string Meaning);
