
namespace Xmip.Surface.Test;

/// <summary>
/// What the cluster configuration tests share: the runtime this estate
/// built — found by the one rule
/// (<see cref="RuntimeLibrary"/>), <c>XMIP_RUNTIME_LIBRARY</c> first, else the
/// library the binding's project copies beside every test assembly — and a
/// cluster's <c>cluster.xmip</c> written from the test cluster's names.
/// </summary>
internal static class Estate
{
    /// <summary>The test cluster, whose names every test takes.</summary>
    public static readonly TestCluster Cluster = TestCluster.Read();

    /// <summary>The Receive Location the written cluster shares.</summary>
    public const string Location = "drop";

    /// <summary>A comment the written cluster holds, which every edit keeps.</summary>
    public const string Comment = "# The cluster, as the desktop is given it.";

    /// <summary>A cluster's file declaring the test cluster's first two
    /// nodes, written into <paramref name="directory"/> and opened.</summary>
    public static ClusterConfiguration Written(string directory)
    {
        string path = Path.Combine(directory, "cluster.xmip");
        File.WriteAllText(path, $"""
            {Comment}
            [service]
            name = "xmip"
            cluster_name = "{Cluster.Name}"

            [[receive_locations]]
            name = "{Location}"
            address = "C:/xmip/in"

            [nodes.{Cluster.Nodes[0]}]

            [nodes.{Cluster.Nodes[1]}]

            """);

        return ClusterConfiguration.Open(path);
    }

    /// <summary>The Send Port of the Xmip Application <see cref="Large"/>
    /// writes, which takes large Messages.</summary>
    public const string LargeSendPort = "Billing";

    /// <summary>The cluster <see cref="Written"/> writes, with the large
    /// lane's threads tuned and an Xmip Application whose Send Port takes
    /// large Messages and whose Receive Port and Location say nothing of
    /// them (ADR-0018, amendment 2026-12-03), opened.</summary>
    public static ClusterConfiguration Large(string directory)
    {
        string path = Written(directory).Path;
        File.AppendAllText(path, $"""
            [tuning]
            large_threads = 8

            [[xmip_applications]]
            name = "Orders"

            [[xmip_applications.receive_ports]]
            name = "Orders"

            [[xmip_applications.receive_locations]]
            name = "OrdersIn"
            receive_port = "Orders"
            depth = "light"

            [[xmip_applications.send_ports]]
            name = "{LargeSendPort}"
            allow_large_message = true

            """);

        return ClusterConfiguration.Open(path);
    }

    /// <summary>The runtime this estate built.</summary>
    public static string Library()
    {
        string library = RuntimeLibrary.Choose(
            Environment.GetEnvironmentVariable(RuntimeLibrary.EnvironmentVariable),
            RuntimeLibrary.Beside);

        Assert.True(
            File.Exists(library),
            $"no runtime at {library}: run cargo build in module/core/operation/operate, "
                + $"then build this project, or set {RuntimeLibrary.EnvironmentVariable}");

        return library;
    }
}
