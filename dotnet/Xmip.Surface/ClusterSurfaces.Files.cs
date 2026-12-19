namespace Xmip.Surface;

public sealed partial class ClusterSurfaces
{
    /// <summary>The host's explicit source association, independent of published health.</summary>
    public string ConfigurationFile(string? cluster) =>
        Selected(cluster).File;

    /// <summary>Associate each publisher with its explicitly configured source file.</summary>
    public ClusterSurfaces WithConfigurationFiles(string[] files, string basePath)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Length != _surfaces.Length)
        {
            throw new ArgumentException("Each surface needs one configuration reference.",
                nameof(files));
        }

        _configurationFiles = [.. files.Select(file => file.Length == 0
            ? string.Empty : Path.GetFullPath(file, basePath))];
        for (int at = 0; at < _configurationFiles.Length; at++)
        {
            if (!_unnamed[at] || !File.Exists(_configurationFiles[at]))
            {
                continue;
            }

            ClusterConfiguration file = ClusterConfiguration.Open(_configurationFiles[at]);
            if (!file.Views.IsCluster || file.Name.Length == 0)
            {
                continue;
            }

            int other = Array.IndexOf(_clusters, file.Name);
            if (other >= 0 && other != at)
            {
                throw new InvalidOperationException(
                    Twice(file.Name, _surfaces[other], _surfaces[at]));
            }

            _clusters[at] = file.Name;
        }

        return this;
    }
}
