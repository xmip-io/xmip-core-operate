namespace Xmip.Operate;

/// <summary>Native lifecycle counts and historical presentation, never rates.</summary>
public sealed record ProcessMonitor(
    string Active,
    string ActiveTitle,
    IReadOnlyList<MonitorPeriod> Periods,
    IReadOnlyList<MonitorDefinition> Definitions)
{
    /// <summary>Native resources shared by the hosts; absent before a native read.</summary>
    public MonitorLabels? Labels { get; init; }

    /// <summary>Cluster-wide state counts, absent when coverage is incomplete.</summary>
    public string? Standing { get; init; }

    /// <summary>No lifecycle data has been published.</summary>
    public static ProcessMonitor Unknown { get; } = new(
        "–", string.Empty, [], []);

    /// <summary>Read the native lifecycle answer to a scoped Instance query.</summary>
    public static ProcessMonitor Parse(string json) =>
        OperateJson.Read(json, OperateJson.Default.ProcessMonitor);
}

/// <summary>Words and help text owned by the native lifecycle presentation.</summary>
public sealed record MonitorLabels(
    string Heading, string Description, string History, string Choose, string PeriodTitle,
    string Empty, string Active, string Completed, string Mean, string Range);

/// <summary>A native history-period choice and its completed count.</summary>
public sealed record MonitorPeriod(string Period, string Label, string Completed, string Title);

/// <summary>One configured Work Process, replicas counted once by the runtime.</summary>
public sealed record MonitorDefinition(
    string Name,
    string Active,
    string Standing,
    string Title,
    string Outlook,
    string OutlookTitle,
    IReadOnlyList<MonitorHistory> History);

/// <summary>Native historical duration statistics and their sample coverage.</summary>
public sealed record MonitorHistory(
    string Period, string Completed, string Mean, string Range, string Title);
