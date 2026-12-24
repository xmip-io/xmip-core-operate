namespace Xmip.Surface;

public sealed partial class ClusterSurfaces
{
    /// <summary>Follow an editor save without reopening a closed file or replacing
    /// a connected publisher. Keep the last valid design through partial writes.</summary>
    public void RefreshConfiguration(string cluster, string path)
    {
        Selection current = Selected(cluster);
        if (current.Name != cluster || !SameFile(current.File, path)
            || !Path.IsPathFullyQualified(path))
        {
            return;
        }

        if (current.Surface is ConfigurationOperator previous)
        {
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return;
            }

            if (previous.Text == text
                || !ConfigurationViews.TryRead(text, out ConfigurationViews views, out _)
                || !views.IsCluster || views.Cluster.Length == 0)
            {
                return;
            }

            lock (_naming)
            {
                int index = _loaded.IndexOf(current);
                if (index < 0 || (views.Cluster != cluster && Holds(views.Cluster)))
                {
                    return;
                }

                _loaded[index] = new(views.Cluster, new ConfigurationOperator(views, path, text),
                    path);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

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
