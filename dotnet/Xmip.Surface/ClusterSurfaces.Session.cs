namespace Xmip.Surface;

public sealed partial class ClusterSurfaces
{
    private bool _ownsSources = true;
    private RoleContext? _viewer;

    /// <summary>Bind the host session to its own proof before handing it to views.</summary>
    public ClusterSurfaces ForViewer(RoleContext viewer)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        if (_viewer is not null)
        {
            throw new InvalidOperationException("This session already has a viewer.");
        }
        _viewer = viewer;
        return this;
    }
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
    public string LoadConfiguration(string text, string filename, string? path = null,
        string? selected = null)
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

        string file = path is null ? Path.GetFileName(filename) : Path.GetFullPath(path);
        lock (_naming)
        {
            Tabs before = Capture(selected);
            int configured = Array.IndexOf(Named(), views.Cluster);
            if (configured >= 0 && _configurationFiles.Length == _surfaces.Length
                && SameFile(_configurationFiles[configured], file))
            {
                if (_closedSources.Remove(_surfaces[configured]))
                {
                    Remember(before);
                }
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

                Selection next = new(views.Cluster,
                    new ConfigurationOperator(views, file, text), file);
                int index = _loaded.FindIndex(entry => entry.Name == views.Cluster);
                if (index < 0)
                {
                    _loaded.Add(next);
                    Remember(before);
                }
                else
                {
                    _loaded[index] = next;
                }
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return views.Cluster;
    }

    /// <summary>Close a local view; its source file and running nodes are untouched.</summary>
    public void Close(string cluster, string? selected = null)
    {
        lock (_naming)
        {
            if (!Holds(cluster))
            {
                return;
            }

            Remember(Capture(selected ?? cluster));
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
                // An unnamed startup source must never displace a loaded file.
                if (_loaded.Count > 0 && names[at].Length == 0)
                {
                    continue;
                }

                if (!_closedSources.Contains(_surfaces[at]))
                {
                    entries.Add(new(names[at], _surfaces[at],
                        _configurationFiles.Length == _surfaces.Length
                            ? _configurationFiles[at] : string.Empty));
                }
            }

            entries.AddRange(_loaded);
            if (_viewer is { } viewer)
            {
                entries.RemoveAll(entry => viewer.At(entry.Name) == Role.None);
            }
            return [.. entries];
        }
    }

    private Selection Selected(string? cluster)
    {
        Selection[] entries = Available();
        // A named request must never move to a different cluster after revocation.
        Selection? match = entries.FirstOrDefault(entry => entry.Name == cluster);
        if (_viewer is null || string.IsNullOrEmpty(cluster))
        {
            match ??= entries.FirstOrDefault();
        }
        return match ?? new(string.Empty, _empty, string.Empty);
    }

    private static bool SameFile(string first, string second) => string.Equals(first, second,
        OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private sealed record Selection(string Name, IOperatorSurface Surface, string File);
}
