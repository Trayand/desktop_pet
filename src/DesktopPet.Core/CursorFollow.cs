namespace DesktopPet.Core;

public readonly record struct CursorInputs(
    PxPoint Cursor, double PetCx, double PetFeetY, int PetMonitor, int CursorMonitor,
    int SizePx, double Scale, bool Napping,
    bool AllowAbove = false, bool Chasing = false, bool ClimbChasing = false, bool FreeRoam = false);

public readonly record struct CursorDecision(
    int LookDirection, bool ChaseAllowed, int ChaseDirection, double ChaseDistanceArt, bool ChaseAbove = false, double? TargetY = null);

/// <summary>
/// Look/chase decision (D-06). Stores no cursor coordinate beyond the call.
/// ChaseAbove is a separate signal (cursor above the pet, climbing chase allowed) so the
/// level-only ChaseAllowed contract of the existing tests is untouched.
/// </summary>
public sealed class CursorFollow
{
    public const int ChaseCooldownSeconds = 60;
    public const int ChaseMaxSeconds = 8;
    public const int StopShortArt = 40;
    public const int LookDeadZoneArt = 8;

    private TimeSpan? _lastChase;

    public CursorDecision Evaluate(CursorInputs i, TimeSpan now)
    {
        if (i.Napping) return new(0, false, 0, 0);
        double scale = i.Scale > 0 ? i.Scale : 1.0;
        if (i.FreeRoam) return EvaluateFree(i, now, scale);
        double dx = i.Cursor.X - i.PetCx;
        double distArt = Math.Abs(dx) / scale;
        bool sameMonitor = i.CursorMonitor == i.PetMonitor;
        // Chasing and ClimbChasing are supplied by the controller from the agent's own running-chase
        // state, so the cooldown that begins with a chase cannot end that same chase.
        bool cooled = i.Chasing || i.ClimbChasing
            || _lastChase is not { } t || now - t >= TimeSpan.FromSeconds(ChaseCooldownSeconds);
        bool above = i.ClimbChasing ? i.Cursor.Y < i.PetFeetY : i.Cursor.Y < i.PetFeetY - 1.5 * i.SizePx;
        bool wantAbove = i.AllowAbove && above && sameMonitor && cooled;
        if (distArt < LookDeadZoneArt) return new(0, false, 0, 0, wantAbove);

        int dir = dx > 0 ? 1 : -1;
        bool level = i.Cursor.Y >= i.PetFeetY - 1.5 * i.SizePx && i.Cursor.Y <= i.PetFeetY + 0.25 * i.SizePx;
        // While a chase runs, only the dead zone ends it; the agent does its own stop-short arrival.
        bool far = i.Chasing ? distArt > LookDeadZoneArt : distArt > StopShortArt + LookDeadZoneArt;

        if (sameMonitor && level && far && cooled)
            return new(dir, true, dir, Math.Max(0, distArt - StopShortArt), wantAbove);
        return new(dir, false, 0, 0, wantAbove);
    }

    /// <summary>
    /// Whole-desktop mode: the chase is 2D, so the cursor need not be level with the pet; distance is measured from the body
    /// centre. TargetY is the cursor Y for this one decision (the agent heads for that point); it is never kept here.
    /// ChaseAbove stays false: there is no climbing route in this mode.
    /// </summary>
    private CursorDecision EvaluateFree(CursorInputs i, TimeSpan now, double scale)
    {
        double dx = i.Cursor.X - i.PetCx;
        double dy = i.Cursor.Y - (i.PetFeetY - i.SizePx / 2.0);
        double distArt = Math.Sqrt(dx * dx + dy * dy) / scale;
        bool sameMonitor = i.CursorMonitor == i.PetMonitor;
        bool cooled = i.Chasing || _lastChase is not { } t || now - t >= TimeSpan.FromSeconds(ChaseCooldownSeconds);
        int look = Math.Abs(dx) / scale < LookDeadZoneArt ? 0 : dx > 0 ? 1 : -1;
        if (distArt < LookDeadZoneArt) return new(0, false, 0, 0);
        bool far = i.Chasing ? distArt > LookDeadZoneArt : distArt > StopShortArt + LookDeadZoneArt;
        if (sameMonitor && far && cooled)
            return new(look, true, dx < 0 ? -1 : 1, Math.Max(0, distArt - StopShortArt), false, i.Cursor.Y);
        return new(look, false, 0, 0);
    }

    public void NoteChaseStarted(TimeSpan now) => _lastChase = now;

    public void Reset() => _lastChase = null;
}
