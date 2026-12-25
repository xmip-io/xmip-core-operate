using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// Section 18 of <c>include/xmip_operate.h</c>, crossed by P/Invoke
/// (ADR-0009, amendments 2026-10-03, 2026-10-06 and 2026-11-01): the role a
/// word names, what a role is called and may do, the callers the runtime
/// proved, held behind opaque handles (<see cref="HeldCaller"/>), and the
/// one check every act passes — the gate a node's operate listener asks
/// too, so a screen and a node refuse in the same words and no name a host
/// passes is a caller. A role crosses as its number, least first:
/// 0 Observer, 1 Operator, 2 Developer, 3 Administrator.
/// </summary>
/// <remarks>Pure in the header's sense: one instance serves a whole process
/// from any thread.</remarks>
public sealed class RuntimeSecurityRoles
{
    // Who a caller is, or why it was refused, is a sentence this long or
    // less.
    private const int Said = 1024;

    // A node's build only: false in a remote build.
    private readonly bool _proves;

    internal RuntimeSecurityRoles(nint library)
    {
        _proves = NativeLibrary.TryGetExport(library, OperateAbi.CallerProcessEntrypoint, out _);
    }

    /// <summary>The symbols this binds, each of which a runtime must export;
    /// <c>xmip_caller_process_v1</c>, a node's build's alone, is bound where
    /// it is exported.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } =
    [
        OperateAbi.DirectoryRoleEntrypoint,
        OperateAbi.SecurityRoleNamedEntrypoint,
        OperateAbi.SecurityRoleWordsEntrypoint,
        OperateAbi.ActAdmittedEntrypoint,
        OperateAbi.CallerHoldEntrypoint,
        OperateAbi.CallerReleaseEntrypoint,
        OperateAbi.CallerNamedEntrypoint,
    ];

    /// <summary>Recheck the proven caller against the selected cluster.</summary>
    public int? DirectoryRole(HeldCaller? caller, string cluster)
    {
        ArgumentNullException.ThrowIfNull(cluster);
        return RuntimeExports.DirectoryRole(caller?.Handle ?? 0, cluster, out int role)
            == XmipStatus.Ok ? role : null;
    }

    /// <summary>The role <paramref name="word"/> names, Observer's (0) for
    /// any other word.</summary>
    public int Named(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        return RuntimeExports.SecurityRoleNamed(word, out int role) == XmipStatus.Ok ? role : 0;
    }

    /// <summary>What <paramref name="role"/> is called and what it may do;
    /// empty for a number that is no role.</summary>
    public (string Word, string Description) Words(int role)
    {
        XmipStatus status =
            RuntimeExports.SecurityRoleWords(role, out XmipStr word, out XmipStr description);

        // Static words: they outlive the call.
        unsafe
        {
            return status == XmipStatus.Ok
                ? (word.Read(), description.Read())
                : (string.Empty, string.Empty);
        }
    }

    /// <summary>
    /// The caller this process is: the account it runs as, read by the
    /// runtime from the operating system and verified by its authentication
    /// gate (<c>xmip_caller_process_v1</c>) — the desktop's caller, never
    /// the environment's word, in <paramref name="caller"/>. False, with the
    /// refusal in <paramref name="refusal"/>, where the gate refused it or the
    /// runtime is a remote build, which runs no gate.
    /// </summary>
    public bool TryProcess(
        [NotNullWhen(true)] out HeldCaller? caller,
        [NotNullWhen(false)] out string? refusal)
    {
        caller = null;

        if (!_proves)
        {
            refusal = "this runtime is a remote build: it proves no caller of its own";
            return false;
        }

        // Asked once: asking again would hold the caller twice.
        Span<ulong> held = [0];
        XmipStatus status = NativeOnce.Ask(
            held,
            Said,
            static (held, into, out length) =>
                RuntimeExports.CallerProcess(out held[0], into, (nuint)into.Length, out length),
            out string said);

        if (status != XmipStatus.Ok)
        {
            refusal = said;
            return false;
        }

        if (held[0] == 0)
        {
            refusal = "the runtime's gate proved no caller";
            return false;
        }

        caller = new HeldCaller(this, held[0], said);
        refusal = null;
        return true;
    }

    /// <summary>Who the caller <paramref name="caller"/> holds is, as the
    /// runtime's gate answered; empty for no one.</summary>
    public string CallerName(ulong caller)
    {
        return NativeAnswer.Ask(
            caller,
            Said,
            static (held, into, out length) =>
                RuntimeExports.CallerNamed(held, into, (nuint)into.Length, out length),
            static (_, _, name) => Encoding.UTF8.GetString(name));
    }

    /// <summary>
    /// Whether <paramref name="caller"/> — a caller the runtime proved and
    /// holds; null, or one released, revoked or expired, for no one —
    /// holding <paramref name="role"/> may <paramref name="act"/> on
    /// <paramref name="target"/>; where not, the refusal in
    /// <paramref name="refusal"/>.
    /// </summary>
    public bool Admitted(
        HeldCaller? caller,
        int role,
        string act,
        string target,
        [NotNullWhen(false)] out string? refusal)
    {
        ArgumentNullException.ThrowIfNull(act);
        ArgumentNullException.ThrowIfNull(target);

        XmipStatus status = NativeOnce.Ask(
            (Caller: caller?.Handle ?? 0, Role: role, Act: act, Target: target),
            Said,
            static (state, into, out length) => RuntimeExports.ActAdmitted(
                state.Caller,
                state.Role,
                state.Act,
                state.Target,
                into,
                (nuint)into.Length,
                out length),
            out string said);

        if (status is not (XmipStatus.Ok or XmipStatus.Auth))
        {
            throw new InvalidOperationException(
                $"the runtime answered an act's admission with {status}");
        }

        refusal = status == XmipStatus.Ok ? null : said;
        return refusal is null;
    }

    // A caller the runtime handed out, held: the handle and who it is.
    internal HeldCaller? Held(ulong caller, string name)
    {
        return caller == 0 ? null : new HeldCaller(this, caller, name);
    }

    /// <summary>A holder of its own for the caller <paramref name="caller"/>
    /// holds — a handle carried where an object cannot be, as a request's
    /// claim — released when disposed; null where it is no one: released,
    /// revoked, expired or never handed out.</summary>
    public HeldCaller? Hold(ulong caller)
    {
        return RuntimeExports.CallerHold(caller, out ulong again) == XmipStatus.Ok && again != 0
            ? new HeldCaller(this, again, CallerName(again))
            : null;
    }

    internal static void Release(ulong caller)
    {
        RuntimeExports.CallerRelease(caller);
    }
}
