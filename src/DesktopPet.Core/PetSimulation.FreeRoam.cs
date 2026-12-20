namespace DesktopPet.Core;

/// <summary>
/// "Whole desktop" motion (<see cref="MovementMode.FreeRoam"/>): no gravity and no window surfaces. A grounded pet walks in a
/// straight line to a goal point (or horizontally on a plain walk intent); a released pet slides with friction and bounces softly
/// off the edges of its work area, then stops. The whole sprite always stays inside the work area the pet is in.
/// The platformer steps in PetSimulation.cs are not used in this mode and are unchanged.
/// </summary>
public sealed partial class PetSimulation
{
    private double? _goalX, _goalFeetY;
    private double _goalSpeedArt;

    public MovementMode Mode { get; private set; } = MovementMode.Platform;

    /// <summary>True while a free-roam goal walk is under way.</summary>
    public bool HasFreeGoal => _goalX is not null;

    /// <summary>Latched true when the last free-roam goal was reached; cleared by a new goal or any walk intent.</summary>
    public bool FreeGoalReached { get; private set; }

    /// <summary>
    /// Switches the motion model. Only the mode changes here: the agent decides what happens to a pet that is mid-air,
    /// climbing or walking (see PetAgent.SetMovementMode).
    /// </summary>
    public void SetMode(MovementMode mode)
    {
        if (mode == Mode) return;
        EndFlight();
        Mode = mode;
        ClearFreeGoal();
        FreeGoalReached = false;
    }

    /// <summary>
    /// Whole-desktop mode: walk straight to (cx, feetY) at <paramref name="speedArt"/> art px/s. The goal is clamped into the
    /// current work area first. Ignored outside free-roam mode or for non-finite input.
    /// </summary>
    public void SetFreeGoal(double cx, double feetY, double speedArt)
    {
        if (Mode != MovementMode.FreeRoam || !double.IsFinite(cx) || !double.IsFinite(feetY)
            || !double.IsFinite(speedArt) || speedArt <= 0) return;
        _walkArt = 0;
        var (gx, gy) = ClampFree(cx, feetY);
        _goalX = gx;
        _goalFeetY = gy;
        _goalSpeedArt = speedArt * SpeedScale;
        FreeGoalReached = false;
    }

    /// <summary>The clamped goal (feet centre) of the running free-roam walk; null when none.</summary>
    public (double Cx, double FeetY)? FreeGoal => _goalX is { } x && _goalFeetY is { } y ? (x, y) : null;

    private void ClearFreeGoal()
    {
        _goalX = null;
        _goalFeetY = null;
        _goalSpeedArt = 0;
        FreeGoalReached = false;
    }

    private FreeBounds? FreeBoundsNow() =>
        FreeRoam.AreaFor(World, Cx, FeetY, SizePx) is { } a ? FreeRoam.BoundsIn(a, SizePx) : null;

    /// <summary>Clamps a feet-centre point into the work area it lies in (or the nearest one).</summary>
    public (double Cx, double FeetY) ClampFree(double cx, double feetY)
    {
        if (FreeRoam.AreaFor(World, cx, feetY, SizePx) is not { } a) return (cx, feetY);
        var b = FreeRoam.BoundsIn(a, SizePx);
        return (b.ClampCx(cx), b.ClampFeetY(feetY));
    }

    private void FreeGroundStep(double h, ref SimEvents ev, ref WallSide? wall)
    {
        if (_goalX is { } gx && _goalFeetY is { } gy)
        {
            var dx = gx - Cx;
            var dy = gy - FeetY;
            var dist = Math.Sqrt(dx * dx + dy * dy);
            var speed = _goalSpeedArt * Scale;
            if (dist <= speed * h || dist < 1e-6)
            {
                Cx = gx;
                FeetY = gy;
                Vx = 0;
                Vy = 0;
                _goalX = null;
                _goalFeetY = null;
                FreeGoalReached = true;
            }
            else
            {
                Vx = dx / dist * speed;
                Vy = dy / dist * speed;
                Cx += Vx * h;
                FeetY += Vy * h;
            }
        }
        else if (_walkArt != 0)
        {
            Vx = _walkArt * Scale;
            Vy = 0;
            Cx += Vx * h;
        }
        else if (Vx != 0 || Vy != 0)
        {
            var f = Math.Exp(-_t.FrictionK * h);
            Vx *= f;
            Vy *= f;
            if (Math.Sqrt(Vx * Vx + Vy * Vy) < _t.FrictionStopArt * Scale) { Vx = 0; Vy = 0; }
            Cx += Vx * h;
            FeetY += Vy * h;
        }

        if (FreeBoundsNow() is not { } b) return;
        var nx = b.ClampCx(Cx);
        var ny = b.ClampFeetY(FeetY);
        if (nx != Cx || ny != FeetY)
        {
            // An edge stops the walk; the agent sees HitWall and chooses again.
            if (nx != Cx) wall = nx > Cx ? WallSide.Left : WallSide.Right;
            Cx = nx;
            FeetY = ny;
            Vx = 0;
            Vy = 0;
            _walkArt = 0;
            _goalX = null;
            _goalFeetY = null;
            ev |= SimEvents.HitWall;
        }
    }

    private void FreeSlideStep(double h, ref SimEvents ev, ref WallSide? wall)
    {
        var f = Math.Exp(-_t.FreeSlideFrictionK * h);
        Vx *= f;
        Vy *= f;
        Cx += Vx * h;
        FeetY += Vy * h;

        if (FreeBoundsNow() is { } b)
        {
            var nx = b.ClampCx(Cx);
            var ny = b.ClampFeetY(FeetY);
            if (nx != Cx)
            {
                wall = nx > Cx ? WallSide.Left : WallSide.Right;
                Cx = nx;
                Vx = -Vx * _t.FreeBounceRestitution;
                ev |= SimEvents.Bounced;
            }
            if (ny != FeetY)
            {
                FeetY = ny;
                Vy = -Vy * _t.FreeBounceRestitution;
                ev |= SimEvents.Bounced;
            }
        }

        if (Math.Sqrt(Vx * Vx + Vy * Vy) < _t.FrictionStopArt * Scale)
        {
            // A soft stop on the spot: no fall, no impact speed.
            Vx = 0;
            Vy = 0;
            State = MotionState.Grounded;
            Thrown = false;
            _bounces = 0;
            _jumpFlight = false;
            ev |= SimEvents.Landed;
        }
    }
}
