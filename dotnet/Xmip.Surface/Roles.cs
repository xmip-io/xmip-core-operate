namespace Xmip.Surface;

/// <summary>Helpers over <see cref="Role"/>, so the surfaces agree on what each may do.</summary>
public static class Roles
{
    /// <summary>Whether the role may reach configuration (Developer and up).</summary>
    public static bool MayConfigure(this Role role)
    {
        return role is Role.Developer or Role.Administrator;
    }

    /// <summary>
    /// Whether the role may act on the running estate — pause and resume a
    /// Location, a host, a node or a Subscription, and pause, resume and
    /// remove an Event subscription (Operator and up). An Observer only
    /// watches.
    /// </summary>
    public static bool MayOperate(this Role role)
    {
        return role is Role.Operator or Role.Developer or Role.Administrator;
    }

    /// <summary>What the role may do, in the words every host's badge uses:
    /// the runtime's one description (<c>xmip_security_role_words_v1</c>), so
    /// the web, the desktop and a node's refusal say the same.</summary>
    public static string Describe(this Role role)
    {
        return role == Role.None ? "No access"
            : RuntimeLibrary.Rules.SecurityRoles.Words((int)role).Description;
    }
}
