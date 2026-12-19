using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>Storage facts cross the real native boundary without an execution host.</summary>
public sealed class ProcessPopulationSurfaceTest
{
    [Fact]
    public void RetainedPopulationRemainsScopedWithoutAnyExecutionWindow()
    {
        TestCluster cluster = TestCluster.Read();
        using TestFolder place = new("process-population");
        string file = place.Inside("population.xmip");
        File.WriteAllText(file, $$"""
            node = "{{cluster.Scope}}"
            [[process_populations]]
            node = "{{cluster.NodeScope(0)}}"
            cluster = "{{cluster.Scope}}"
            work_process = "Orders"
            [process_populations.lifecycle]
            definition = "configured"
            observed_unix_nanos = 100
            since_unix_nanos = 1
            complete = true
            history_complete = true
            active = 7
            running = 2
            waiting = 4
            suspended = 1
            dismissed = 0
            [[process_populations.lifecycle.history]]
            period = "all"
            label = "All captured history"
            from_unix_nanos = 1
            to_unix_nanos = 100
            completed = 42
            timed = 0
            """);
        using SnapshotOperator snapshot = new(file);
        WorkProcessInstanceList listed = snapshot.WorkProcessInstances();
        Assert.Empty(listed.WorkProcesses);
        Assert.Single(listed.Populations);
        ProcessMonitor monitor = new WorkProcessInstanceQuery
        {
            Location = cluster.Scope,
        }.Lifecycle(listed);
        Assert.Equal("7", monitor.Active);
        Assert.Equal("42",
            Assert.Single(monitor.Periods, period => period.Period == "all").Completed);
        Assert.Equal("Orders", Assert.Single(monitor.Definitions).Name);
        Assert.Empty(new WorkProcessInstanceQuery
        {
            Location = cluster.Scope + "-other",
        }.Lifecycle(listed).Definitions);
    }
}
