namespace DesktopPet.Core.Prank;

/// <summary>
/// Pure mapping from gate outcome to the live status text under each prank toggle (D-10).
/// The unverified sentence is checked first so it is always shown for unverified kinds.
/// Strings never contain icon names or window titles.
/// <para>
/// Wording rule (owner report 2026-12-11): "Waiting:" for a reason that passes by itself (you are using the PC, a
/// fullscreen app, a lock, a pause), "Off:" for one that needs the user to change something, and the plain way to
/// change it where there is one. <see cref="WithCadence"/> adds when the next prank may come.
/// </para>
/// </summary>
public static class PrankStatusLine
{
    public const string NotVerified = "Off: not verified on this PC yet";
    public const string Off = "Off";
    public const string On = "On";
    public const string Fullscreen = "Waiting: a fullscreen app is in front";
    public const string Paused = "Waiting: the pet is paused";
    public const string Locked = "Waiting: the PC is locked";
    public const string Hidden = "Waiting: the pet is hidden";
    public const string Busy = "Waiting: Windows is busy (presentation or do-not-disturb mode)";
    public const string Remote = "Off: this is a remote desktop session";
    public const string UserActive = "Waiting: you're using the PC (a prank needs 10 s without mouse or keyboard)";
    public const string AutoArrange =
        "Off: desktop icons are auto-arranged (right-click the desktop, View, turn off Auto arrange icons)";
    public const string AlignToGrid =
        "Off: desktop icons snap to a grid (right-click the desktop, View, turn off Align icons to grid, then move one icon a little)";
    public const string IconsHidden = "Off: desktop icons are hidden";
    public const string Elevated = "Waiting: an administrator window is in front";
    public const string ShellNotReady = "Waiting: the desktop is not ready yet";
    public const string NotAcknowledged = "Off: waiting for your confirmation";
    public const string NotImplemented = "Off: not available yet";
    public const string Running = "On: playing a prank right now";
    public const string Ready = "On: the next prank can start any moment";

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

    /// <summary>
    /// Adds the cadence to a gate status: running now, or when the next prank may come. Only the two states where the
    /// cadence is what the user waits for are changed (On, and "you're using the PC"); every other reason is kept as is,
    /// because it is the thing that must change first.
    /// </summary>
    public static string WithCadence(string gateStatus, bool running, TimeSpan untilDue)
    {
        if (running) return Running;
        if (gateStatus == On)
            return untilDue > TimeSpan.Zero ? "On: next prank in about " + About(untilDue) : Ready;
        if (gateStatus == UserActive && untilDue > TimeSpan.Zero)
            return "On: next prank in about " + About(untilDue) + ", once you leave the PC alone for 10 s";
        return gateStatus;
    }

    /// <summary>"1 min" for anything up to a minute, else whole minutes rounded up.</summary>
    public static string About(TimeSpan t)
    {
        var minutes = (int)Math.Ceiling(t.TotalMinutes);
        return (minutes < 1 ? 1 : minutes) + " min";
    }
}
