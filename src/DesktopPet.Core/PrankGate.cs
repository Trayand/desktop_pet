using DesktopPet.Core.Prank;

namespace DesktopPet.Core;

public enum PrankKind { Icons, Cursor, Windows }

public enum PrankBlockReason
{
    NotImplemented, PanicLatched, PetHidden, Paused, SessionLocked, FullscreenAnyMonitor, ToggleOff,
    NotAcknowledged, KindNotVerified, ShellBusy, RemoteSession, UserActive, ForegroundElevated,
    AutoArrangeOn, AlignToGridOn, IconsHidden, ShellNotReady,
    Allowed
}

/// <summary>State of the desktop icon shell. Default (NotReady) denies.</summary>
public enum IconShellState { NotReady, Ready, AutoArrangeOn, AlignToGridOn, IconsHidden }

/// <summary>Fail-closed environment inputs: every default value denies.</summary>
public readonly record struct PrankEnvironment(
    bool Acknowledged = false,
    bool ShellQuiet = false,
    bool LocalSession = false,
    TimeSpan UserIdle = default,
    bool ForegroundSafe = false,
    IconShellState IconShell = IconShellState.NotReady);

public readonly record struct PrankContext(
    HideReason Hidden, bool Paused, bool SessionLocked, bool AnyMonitorFullscreen, bool ToggleOn,
    PrankEnvironment Env = default);

public readonly record struct PrankDecision(bool Allowed, PrankBlockReason Reason);

/// <summary>
/// Ordered safety gate for pranks. IsImplemented is flipped per kind only by the plan that delivers that
/// prank (D-17). The verified flag (D-14) is an additional gate evaluated inside Evaluate.
/// A fullscreen app on ANY monitor blocks pranks and the pet's own per-monitor hiding are two separate
/// rules; they must not be unified. User pause blocks pranks.
/// </summary>
public static class PrankGate
{
    public static readonly TimeSpan MinIdle = TimeSpan.FromSeconds(10);

    public static bool IsImplemented(PrankKind kind) => kind switch
    {
        PrankKind.Icons => true,
        PrankKind.Cursor => true,
        PrankKind.Windows => true,
        _ => false,
    };

    public static PrankDecision Evaluate(PrankKind kind, PrankContext ctx) =>
        Evaluate(IsImplemented(kind), PrankVerification.IsVerified(kind), kind, ctx);

    internal static PrankDecision Evaluate(bool implemented, bool verified, PrankKind kind, PrankContext ctx)
    {
        if (!implemented) return Deny(PrankBlockReason.NotImplemented);
        if ((ctx.Hidden & HideReason.Panic) != 0) return Deny(PrankBlockReason.PanicLatched);
        if (ctx.Hidden != HideReason.None) return Deny(PrankBlockReason.PetHidden);
        if (ctx.Paused) return Deny(PrankBlockReason.Paused);
        if (ctx.SessionLocked) return Deny(PrankBlockReason.SessionLocked);
        if (ctx.AnyMonitorFullscreen) return Deny(PrankBlockReason.FullscreenAnyMonitor);
        if (!ctx.ToggleOn) return Deny(PrankBlockReason.ToggleOff);

        var env = ctx.Env;
        if (!env.Acknowledged) return Deny(PrankBlockReason.NotAcknowledged);
        if (!verified) return Deny(PrankBlockReason.KindNotVerified);
        if (!env.ShellQuiet) return Deny(PrankBlockReason.ShellBusy);
        if (!env.LocalSession) return Deny(PrankBlockReason.RemoteSession);
        if (env.UserIdle < MinIdle) return Deny(PrankBlockReason.UserActive);

        switch (kind)
        {
            case PrankKind.Icons:
                switch (env.IconShell)
                {
                    case IconShellState.AutoArrangeOn: return Deny(PrankBlockReason.AutoArrangeOn);
                    case IconShellState.AlignToGridOn: return Deny(PrankBlockReason.AlignToGridOn);
                    case IconShellState.IconsHidden: return Deny(PrankBlockReason.IconsHidden);
                    case IconShellState.Ready: break;
                    default: return Deny(PrankBlockReason.ShellNotReady);
                }
                break;
            case PrankKind.Cursor:
            case PrankKind.Windows:
                if (!env.ForegroundSafe) return Deny(PrankBlockReason.ForegroundElevated);
                break;
            default:
                return Deny(PrankBlockReason.NotImplemented);
        }
        return new PrankDecision(true, PrankBlockReason.Allowed);
    }

    private static PrankDecision Deny(PrankBlockReason r) => new(false, r);
}
