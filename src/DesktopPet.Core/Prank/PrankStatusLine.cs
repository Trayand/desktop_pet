namespace DesktopPet.Core.Prank;

/// <summary>
/// Pure mapping from gate outcome to the live status text under each prank toggle (D-10).
/// The unverified sentence is checked first so it is always shown for unverified kinds.
/// Strings never contain icon names or window titles.
/// </summary>
public static class PrankStatusLine
{
    public const string NotVerified = "Off: not verified on this PC yet";
    public const string Off = "Off";
    public const string On = "On";
    public const string Fullscreen = "Off: a fullscreen app is in front";
    public const string Paused = "Off: the pet is paused";
    public const string Locked = "Off: the session is locked";
    public const string Hidden = "Off: the pet is hidden";
    public const string Busy = "Off: Windows is busy";
    public const string Remote = "Off: remote session";
    public const string UserActive = "Off: waiting for you to be idle";
    public const string AutoArrange = "Off: Auto-arrange is on";
    public const string AlignToGrid = "Off: Align to grid is on";
    public const string IconsHidden = "Off: desktop icons are hidden";
    public const string Elevated = "Off: an administrator window is in front";
    public const string ShellNotReady = "Off: the desktop is not ready";
    public const string NotAcknowledged = "Off: waiting for your confirmation";
    public const string NotImplemented = "Off: not available yet";

    public static string Describe(PrankKind kind, PrankContext ctx) =>
        Describe(kind, ctx, PrankVerification.IsVerified(kind));

    internal static string Describe(PrankKind kind, PrankContext ctx, bool verified)
    {
        if (!verified) return NotVerified;
        // Evaluate as if implemented: the status reflects the live reason, the verified flag is handled above.
        return For(PrankGate.Evaluate(true, true, kind, ctx).Reason);
    }

    public static string For(PrankBlockReason reason) => reason switch
    {
        PrankBlockReason.Allowed => On,
        PrankBlockReason.ToggleOff => Off,
        PrankBlockReason.FullscreenAnyMonitor => Fullscreen,
        PrankBlockReason.Paused => Paused,
        PrankBlockReason.SessionLocked => Locked,
        PrankBlockReason.PanicLatched or PrankBlockReason.PetHidden => Hidden,
        PrankBlockReason.ShellBusy => Busy,
        PrankBlockReason.RemoteSession => Remote,
        PrankBlockReason.UserActive => UserActive,
        PrankBlockReason.AutoArrangeOn => AutoArrange,
        PrankBlockReason.AlignToGridOn => AlignToGrid,
        PrankBlockReason.IconsHidden => IconsHidden,
        PrankBlockReason.ForegroundElevated => Elevated,
        PrankBlockReason.ShellNotReady => ShellNotReady,
        PrankBlockReason.NotAcknowledged => NotAcknowledged,
        PrankBlockReason.KindNotVerified => NotVerified,
        PrankBlockReason.NotImplemented => NotImplemented,
        _ => Off,
    };
}
