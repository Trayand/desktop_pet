namespace DesktopPet.Core.Toys;

/// <summary>
/// Toys (0.3.0): the laser pointer. A small red dot drawn a little below and to the right of the cursor that follows it smoothly
/// while the pointer is on. It turns itself off after <see cref="Timeout"/>. It only ever READS the cursor position the controller
/// passes in; nothing here (or anywhere in the toys) moves the real cursor. Pure: times are passed in.
/// </summary>
public sealed class LaserPointer
{
    /// <summary>The pointer switches itself off after this long.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>Dot offset from the cursor tip (art px, right and down), so the dot never sits under the arrow.</summary>
    public const double OffsetArt = 14;

    /// <summary>Follow rate (1/s): the dot closes about 1 - e^(-rate*dt) of the gap each step.</summary>
    public const double FollowRate = 14;

    /// <summary>Dot diameter in art px (the window is a little bigger for the glow).</summary>
    public const double DotArt = 6;

    private TimeSpan _since;

    public bool IsOn { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }

    /// <summary>Turns it on with the dot at its place by the cursor; restarts the 60 s if already on.</summary>
    public void TurnOn(TimeSpan now, double cursorX, double cursorY, double scale)
    {
        IsOn = true;
        _since = now;
        (X, Y) = Target(cursorX, cursorY, scale);
    }

    public void TurnOff() => IsOn = false;

    /// <summary>True once the pointer has been on for <see cref="Timeout"/>.</summary>
    public bool TimedOut(TimeSpan now) => IsOn && now - _since >= Timeout;

    /// <summary>Seconds left before the timeout (0 when off).</summary>
    public TimeSpan Remaining(TimeSpan now) => IsOn ? (Timeout - (now - _since) is var r && r > TimeSpan.Zero ? r : TimeSpan.Zero) : TimeSpan.Zero;

    /// <summary>Where the dot wants to be for this cursor position.</summary>
    public static (double X, double Y) Target(double cursorX, double cursorY, double scale)
    {
        var s = double.IsFinite(scale) && scale > 0 ? scale : 1;
        return (cursorX + OffsetArt * s, cursorY + OffsetArt * s);
    }

    /// <summary>Moves the dot toward its place by the cursor (exponential smoothing); returns the new dot centre.</summary>
    public (double X, double Y) Follow(double cursorX, double cursorY, double scale, double dtSeconds)
    {
        if (!IsOn || !double.IsFinite(cursorX) || !double.IsFinite(cursorY)) return (X, Y);
        var (tx, ty) = Target(cursorX, cursorY, scale);
        var dt = double.IsFinite(dtSeconds) ? Math.Clamp(dtSeconds, 0, 0.25) : 0;
        var k = 1 - Math.Exp(-FollowRate * dt);
        X += (tx - X) * k;
        Y += (ty - Y) * k;
        if (Math.Abs(tx - X) < 0.5 && Math.Abs(ty - Y) < 0.5) (X, Y) = (tx, ty);
        return (X, Y);
    }
}

/// <summary>What a pet does about the laser dot this tick.</summary>
public enum LaserMoveKind { Run, Pounce, Watch }

/// <summary>
/// A laser move: Run puts the pet's MOUTH at (X, Y) (taskbar and windows: only X counts); Pounce jumps (taskbar and windows) or
/// pounces on the spot (whole desktop) toward <see cref="Dir"/>; Watch sits still facing <see cref="Dir"/>.
/// </summary>
public readonly record struct LaserMove(LaserMoveKind Kind, double X, double Y, int Dir);

/// <summary>One pet for the laser chase (physical px). JumpHeightPx is the apex of a standing jump (0 on the whole desktop).</summary>
public readonly record struct LaserPet(double Cx, double FeetY, double MouthX, double MouthY, double BodyWidthPx, double JumpHeightPx,
    bool FacingLeft, bool SameArea, bool PounceReady);

/// <summary>
/// Toys (0.3.0): laser chase targeting. Pure. Whole desktop: run so the mouth reaches the dot, pounce when it is there. Taskbar and
/// windows: run along the floor until under the dot, then jump at it when it is within jump reach (a dot on the floor right in
/// front is pounced on too); a dot too high to reach is watched. A dot on another monitor is watched. Between pounces a short
/// cooldown (<see cref="PounceCooldownSeconds"/>, kept by the caller) turns a close dot into a watch.
/// </summary>
public static class LaserChase
{
    public const double PounceCooldownSeconds = 1.3;

    /// <summary>A dot within this share of the body width of the mouth (horizontally on the taskbar) is "caught".</summary>
    public const double CatchBodyShare = 0.45;

    /// <summary>Share of the jump apex used as the reach (the arc is short of the apex when the jump also moves forward).</summary>
    public const double JumpReachShare = 0.9;

    public static LaserMove Plan(LaserPet p, double dotX, double dotY, bool freeRoam)
    {
        var dir = dotX < p.Cx ? -1 : dotX > p.Cx ? 1 : (p.FacingLeft ? -1 : 1);
        if (!p.SameArea || !double.IsFinite(dotX) || !double.IsFinite(dotY)) return new LaserMove(LaserMoveKind.Watch, dotX, dotY, dir);
        var near = Math.Max(6, p.BodyWidthPx * CatchBodyShare);
        if (freeRoam)
        {
            var dx = dotX - p.MouthX;
            var dy = dotY - p.MouthY;
            if (Math.Sqrt(dx * dx + dy * dy) <= near)
                return new LaserMove(p.PounceReady ? LaserMoveKind.Pounce : LaserMoveKind.Watch, dotX, dotY, dir);
            return new LaserMove(LaserMoveKind.Run, dotX, dotY, dir);
        }

        var hx = Math.Abs(dotX - p.MouthX);
        var under = Math.Abs(dotX - p.Cx) <= p.BodyWidthPx; // the dot is over (or just in front of) the pet
        if (hx > near && !under) return new LaserMove(LaserMoveKind.Run, dotX, dotY, dir);
        var above = p.FeetY - dotY; // height of the dot above the feet
        if (above < 0) return new LaserMove(hx > near ? LaserMoveKind.Run : LaserMoveKind.Watch, dotX, dotY, dir); // below this floor
        var reach = (p.FeetY - p.MouthY) + p.JumpHeightPx * JumpReachShare;
        if (above <= reach)
            return new LaserMove(p.PounceReady ? LaserMoveKind.Pounce : LaserMoveKind.Watch, dotX, dotY, hx <= near / 2 ? 0 : dir);
        return new LaserMove(hx > near ? LaserMoveKind.Run : LaserMoveKind.Watch, dotX, dotY, dir); // too high: wait under it
    }
}
