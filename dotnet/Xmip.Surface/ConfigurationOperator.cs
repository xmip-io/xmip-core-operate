using Xmip.Abi.Operate;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>A loaded design supplies identity, never invented operational readings.</summary>
internal sealed class ConfigurationOperator(ConfigurationViews? views, string file, string text)
    : IOperatorSurface
{
    public string Text { get; } = text;

    public string Source { get; } = views is null
        ? "No cluster loaded. Use Xmip → Load cluster configuration…"
        : $"Configuration: {file} — no live monitor connected";

    public IReadOnlyList<HealthRecord> Health(string scope) => [];

    public MeasurementRecord? Measure(string scope, Counted counted) => null;

    public PublishedNaming Naming() => new(views?.ShortName ?? string.Empty, file);

    public string PauseScope(string scope, string who, HeldCaller? caller) =>
        "REFUSED: no live monitor connected";

    public string ResumeScope(string scope, HeldCaller? caller) =>
        "REFUSED: no live monitor connected";
}
