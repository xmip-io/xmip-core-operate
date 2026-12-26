using Microsoft.Extensions.Configuration;
using Xmip.Operate;

namespace Xmip.Surface;

/// <summary>Installed callers require directory membership. Only isolated runs
/// may name a tester, and a stated role applies only to that tester.</summary>
public sealed class RoleAssignment(Role? stated, IDirectory? directory, bool installed = false)
{
    private bool Isolated { get; init; }

    /// <summary>Explicit Development or Test for work on Xmip itself.</summary>
    public const string ModeKey = "Xmip:Mode";

    /// <summary>The configuration key a run states a role under, in the host's
    /// <c>[Xmip]</c> table.</summary>
    public const string ConfigurationKey = "Xmip:Role";

    /// <summary>The environment variable a run states a role in.</summary>
    public const string EnvironmentVariable = "XMIP_ROLE";

    /// <summary>The configuration key naming the directory's kind.</summary>
    public const string DirectoryKey = "Xmip:Directory";

    /// <summary>Use installed security unless an isolated run explicitly names
    /// its tester.</summary>
    public static RoleAssignment From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (configuration[ModeKey] is not ("Development" or "Test")
            || configuration[DirectoryKey] != TesterDirectory.Kind
            || Environment.GetEnvironmentVariable("XMIP_INSTALLATION_MODE") == "Installed"
            || Environment.GetEnvironmentVariable("XMIP_DIRECTORY_ID") is not null
            || Environment.GetEnvironmentVariable("XMIP_DIRECTORY_CHECKPOINT") is not null
            || Environment.GetEnvironmentVariable("XMIP_DIRECTORY_SNAPSHOT") is not null)
        {
            return new RoleAssignment(null, null, installed: true);
        }

        string? said = configuration[ConfigurationKey];
        TesterDirectory asked = new([ProcessAccount(), configuration[TesterDirectory.TesterKey]]);
        return new RoleAssignment(
            string.IsNullOrWhiteSpace(said) ? Role.Operator : Parse(said), asked)
        { Isolated = true };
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
        Role? granted = caller is null ? null : directory?.RoleOf(caller.Name);
        Role role = granted is null ? Role.None : stated ?? granted.Value;
        return new RoleContext(role, caller, installed) { Isolated = Isolated };
    }
}
