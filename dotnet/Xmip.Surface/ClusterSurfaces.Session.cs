namespace Xmip.Surface;

public sealed partial class ClusterSurfaces
{
    private bool _ownsSources = true;
    private readonly HashSet<IOperatorSurface> _closedSources = [];
    private readonly List<Selection> _loaded = [];
    private readonly ConfigurationOperator _empty = new(null, string.Empty, string.Empty);

    /// <summary>The local selection changed, independently of live publications.</summary>
    public event EventHandler? Changed;

    /// <summary>An independent selection over these publishers; closing never stops them.</summary>
    public ClusterSurfaces Session()
    {
        _ = Named();
        return new ClusterSurfaces([.. _clusters], [.. _surfaces])
        {
            _configurationFiles = [.. _configurationFiles],
            _ownsSources = false,
        };
    }

    /// <summary>Load a configuration locally, without starting or connecting nodes.</summary>
    public string LoadConfiguration(string text, string filename, string? path = null)
    {
        if (!ConfigurationViews.TryRead(text, out ConfigurationViews views, out string refusal))
        {
            throw new ArgumentException(refusal, nameof(text));
        }

        if (!views.IsCluster || views.Cluster.Length == 0)
        {
            throw new ArgumentException(
                "Choose a named cluster configuration, not a node slice or snapshot.",
                nameof(text));
        }

        string file = path is null ? filename : Path.GetFullPath(path);
        lock (_naming)
        {
            int configured = Array.IndexOf(Named(), views.Cluster);
            if (configured >= 0 && _configurationFiles.Length == _surfaces.Length
                && SameFile(_configurationFiles[configured], file))
            {
                _closedSources.Remove(_surfaces[configured]);
            }
            else
            {
                Selection? previous =
                    Available().FirstOrDefault(entry => entry.Name == views.Cluster);
                if (previous is not null && !SameFile(previous.File, file))
                {
                    throw new ArgumentException(
                        $"Cluster {views.Cluster} is already loaded from {previous.File}.",
                        nameof(text));
                }

                _loaded.RemoveAll(entry => entry.Name == views.Cluster);
                _loaded.Add(new(views.Cluster, new ConfigurationOperator(views, file, text), file));
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return views.Cluster;
    }

    /// <summary>Close a local view; its source file and running nodes are untouched.</summary>
    public void Close(string cluster)
    {
        lock (_naming)
        {
            foreach (Selection entry in Available().Where(entry => entry.Name == cluster))
            {
                if (_surfaces.Contains(entry.Surface))
                {
                    _closedSources.Add(entry.Surface);
                }
            }

            _loaded.RemoveAll(entry => entry.Name == cluster);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The original text of a configuration loaded without a live publisher.</summary>
    public string ConfigurationText(string? cluster) =>
        Selected(cluster).Surface is ConfigurationOperator file ? file.Text : string.Empty;

    /// <summary>Whether this is a loaded configuration with no connected publisher.</summary>
    public bool ConfigurationOnly(string? cluster) =>
        Selected(cluster).Surface is ConfigurationOperator;

    private Selection[] Available()
    {
        lock (_naming)
        {
            string[] names = Named();
            List<Selection> entries = [];
            for (int at = 0; at < _surfaces.Length; at++)
            {
                if (!_closedSources.Contains(_surfaces[at]))
                {
                    entries.Add(new(names[at], _surfaces[at],
                        _configurationFiles.Length == _surfaces.Length
                            ? _configurationFiles[at] : string.Empty));
                }
            }

            entries.AddRange(_loaded);
            return [.. entries];
        }
    }

    private Selection Selected(string? cluster)
    {
        Selection[] entries = Available();
        return entries.FirstOrDefault(entry => entry.Name == cluster)
            ?? entries.FirstOrDefault() ?? new(string.Empty, _empty, string.Empty);
    }

    private static bool SameFile(string first, string second) => string.Equals(first, second,
        OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private sealed record Selection(string Name, IOperatorSurface Surface, string File);
}
