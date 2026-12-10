namespace Xmip.Surface;

/// <summary>Which immutable operator snapshots may have advanced.</summary>
[Flags]
public enum SurfaceChangeKind
{
    /// <summary>Nothing advanced.</summary>
    None = 0,

    /// <summary>The health records.</summary>
    Health = 1,

    /// <summary>The measurements.</summary>
    Measurements = 2,

    /// <summary>The communication topology.</summary>
    Topology = 4,

    /// <summary>The configuration.</summary>
    Configuration = 8,

    /// <summary>Every snapshot; what a watch announces first.</summary>
    All = Health | Measurements | Topology | Configuration,
}
