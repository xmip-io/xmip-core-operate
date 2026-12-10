using Microsoft.Extensions.Configuration;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>
/// The one rule a host grants a caller a role by (ADR-0009, amendments
/// 2026-09-14 and 2026-10-06), for the web and the desktop alike: a caller
/// nothing proved is an Observer and acts on nothing; a role the run states
/// is every proven caller's; else the directory the host was handed answers
/// for the caller; else Observer, so an unstated role grants
/// nothing. The System Tests' permissive identity is its fake directory,
/// <see cref="TesterDirectory"/>, there only where configuration names it.
/// </summary>
/// <param name="stated">The role the run states, or null.</param>
/// <param name="directory">The directory asked where the run states none, or null.</param>
public sealed class RoleAssignment(Role? stated, IDirectory? directory)
{
    /// <summary>The configuration key a run states a role under, in the host's
    /// <c>[Xmip]</c> table.</summary>
    public const string ConfigurationKey = "Xmip:Role";

    /// <summary>The environment variable a run states a role in.</summary>
    public const string EnvironmentVariable = "XMIP_ROLE";

    /// <summary>The configuration key naming the directory's kind.</summary>
    public const string DirectoryKey = "Xmip:Directory";

    /// <summary>
    /// The assignment a host's configuration states: <see cref="ConfigurationKey"/>,
    /// else <see cref="EnvironmentVariable"/>, a word that is no role being
    /// Observer; and the directory <see cref="DirectoryKey"/> names, of which
    /// the one built is <see cref="TesterDirectory.Kind"/>, allowing the
    /// operating system user the host runs as and the subject of the
    /// tester's operator certificate <see cref="TesterDirectory.TesterKey"/>
    /// names. A kind not built is no directory, so a misstatement grants
    /// nothing.
    /// </summary>
    public static RoleAssignment From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        string? said = configuration[ConfigurationKey]
            ?? Environment.GetEnvironmentVariable(EnvironmentVariable);
        IDirectory? asked = string.Equals(
                configuration[DirectoryKey]?.Trim(),
                TesterDirectory.Kind,
                StringComparison.OrdinalIgnoreCase)
            ? new TesterDirectory([ProcessAccount(), configuration[TesterDirectory.TesterKey]])
            : null;

        return new RoleAssignment(string.IsNullOrWhiteSpace(said) ? null : Parse(said), asked);
    }

    /// <summary>
    /// The caller this process is — the desktop's: the account it runs as,
    /// read by the runtime from the operating system and proven by its
    /// authentication gate, held (<c>xmip_caller_process_v1</c>); never the
    /// environment's word. Null where the runtime proved no one.
    /// </summary>
    public static HeldCaller? ProcessCaller()
    {
        return RuntimeLibrary.Rules.SecurityRoles.TryProcess(out HeldCaller? caller, out _)
            ? caller
            : null;
    }

    // The name the runtime proved this process's account by, for the tester
    // directory to know it; null where it proved none.
    private static string? ProcessAccount()
    {
        using HeldCaller? process = ProcessCaller();
        return process?.Name;
    }

    /// <summary>
    /// The role named in configuration, or Observer when unrecognized — the
    /// safe default, so a misconfiguration never grants privilege.
    /// </summary>
    public static Role Parse(string? text)
    {
        return (Role)RuntimeLibrary.Rules.SecurityRoles.Named(text ?? string.Empty);
    }

    /// <summary>The caller <paramref name="caller"/> — one the runtime proved
    /// and holds, or null — and the role this assignment grants them, the
    /// directory asked by the name the runtime's gate answered. The context
    /// holds the caller from here and releases it when disposed.</summary>
    public RoleContext For(HeldCaller? caller)
    {
        Role role = caller is null
            ? Role.Observer
            : stated ?? directory?.RoleOf(caller.Name) ?? Role.Observer;

        return new RoleContext(role, caller);
    }
}
