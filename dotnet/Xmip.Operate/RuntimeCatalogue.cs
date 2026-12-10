using System.Diagnostics.CodeAnalysis;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 12 of <c>include/xmip_operate.h</c>, crossed by P/Invoke: the
/// technologies the runtime carries and the settings each declares
/// (ADR-0064, amendment 2026-09-26). Every technology declares its own
/// settings in its own crate and the runtime's library answers them; this
/// binds the one call once for every .NET surface, so the desktop editor
/// builds a Location's form from the same answer the language server reads.
/// </summary>
/// <remarks>
/// Pure in the header's sense: it reads no snapshot and holds nothing, so one
/// instance serves a whole process from any thread. The answer is the
/// header's JSON, in memory only (ADR-0031 clause 2).
/// </remarks>
public sealed class RuntimeCatalogue
{
    // What a catalogue is in practice, so one call answers; a longer one is
    // asked for again at its true length.
    private const int Catalogued = 64 * 1024;

    internal RuntimeCatalogue()
    {
    }

    /// <summary>Section 12's symbol, which a runtime must export.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
        [OperateAbi.TechnologyCatalogueEntrypoint];

    /// <summary>
    /// The technologies the runtime carries, each with its capability and its
    /// settings, as the header's JSON — or the one <paramref name="technology"/>
    /// names alone, in <paramref name="catalogue"/>. False, with the runtime's
    /// sentence in <paramref name="refusal"/>, when it carries no technology
    /// of that name.
    /// </summary>
    public bool TryRead(
        string? technology,
        [NotNullWhen(true)] out string? catalogue,
        [NotNullWhen(false)] out string? refusal)
    {
        (XmipStatus status, string said) = NativeAnswer.Ask(
            technology ?? string.Empty,
            Catalogued,
            static (name, into, out length) =>
                RuntimeExports.TechnologyCatalogue(name, into, (nuint)into.Length, out length),
            static (_, status, said) => (status, Encoding.UTF8.GetString(said)));

        if (status is not (XmipStatus.Ok or XmipStatus.Invalid))
        {
            throw new InvalidOperationException(
                $"the runtime answered the technology catalogue with {status}");
        }

        if (status == XmipStatus.Ok)
        {
            catalogue = said;
            refusal = null;
            return true;
        }

        catalogue = null;
        refusal = said;
        return false;
    }
}
