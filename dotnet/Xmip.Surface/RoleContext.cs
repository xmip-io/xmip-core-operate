using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>One proof per desktop or browser circuit. Recheck on every use.</summary>
public sealed class RoleContext(Role role, HeldCaller? caller, bool installed = false) : IDisposable
{
    /// <summary>The selected cluster, resolved by the host.</summary>
    public string Cluster { get; set; } = string.Empty;

    /// <summary>Check the actual target even if selection changed during a request.</summary>
    public Role At(string cluster)
    {
        if (!installed)
        {
            return role;
        }

        int? level = RuntimeLibrary.Rules.SecurityRoles.DirectoryRole(Caller, cluster);
        return level is >= 0 and <= 3 ? (Role)level.Value : Role.None;
    }

    internal bool Isolated { get; init; }

    // Only the explicit tester factory can grant a simulated publication.
    // A public constructor's stated role never authorizes an installed write.
    internal bool CanPublish(string target)
    {
        return Caller is { Handle: > 0 } && !string.IsNullOrWhiteSpace(target)
            && (Isolated ? Role.MayConfigure() : installed && At(target).MayConfigure());
    }

    /// <summary>Expiry and proof revocation take effect without a new circuit.</summary>
    public Role Role => At(Cluster);

    private bool RemoteReadOnly { get; init; }

    /// <summary>The phone only displays publications authorized by the remote node.</summary>
    public static RoleContext RemoteObserver() =>
        new(Role.Observer, null) { RemoteReadOnly = true };

    /// <summary>Read access requires a grant or a remote-only observer surface.</summary>
    public bool MayObserve() =>
        RemoteReadOnly
            || (Caller is not null && Role is >= Role.Observer and <= Role.Administrator);

    /// <summary>Only Administrators may manage access and replace Secrets.</summary>
    public bool MayAdminister() => Caller is not null && Role == Role.Administrator;

    /// <summary>The caller the runtime holds, the one the gate takes; null
    /// where nothing proved who asks.</summary>
    public HeldCaller? Caller { get; } = caller;

    /// <summary>Who the caller is, as the runtime's gate answered, to show;
    /// null where nothing proved who asks. Never a caller itself.</summary>
    public string? Who => Caller?.Name;

    /// <summary>Whether this caller may reach configuration.</summary>
    public bool MayConfigure()
    {
        return Caller is not null && Role.MayConfigure();
    }

    /// <summary>Whether this caller may pause and resume the running estate.</summary>
    public bool MayOperate()
    {
        return Caller is not null && Role.MayOperate();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Caller?.Dispose();
    }
}
