namespace DesktopPet.Core;

/// <summary>
/// "Whole desktop" behaviour (<see cref="MovementMode.FreeRoam"/>). The same selector, rests, needs, reactions and events as the
/// platformer; only the moves differ: walks, runs, chases and prop approaches head straight for a 2D point inside the pet's work
/// area, and nothing climbs, jumps, hops or falls. The platformer paths in PetAgent.cs only branch here when the mode is on.
/// </summary>
public sealed partial class PetAgent
{
    /// <summary>True while the pet walks anywhere on the desktop instead of on floors and window tops.</summary>
    public bool FreeRoaming => _sim.Mode == MovementMode.FreeRoam;

    /// <summary>The current movement model.</summary>
    public MovementMode MovementMode => _sim.Mode;

    /// <summary>
    /// Switches the movement model live. Whole desktop to platform: the pet falls to the nearest floor with the normal gravity
    /// (a grounded resting pet keeps resting). Platform to whole desktop: the pet stays where it is; a climb, jump, fall or walk
    /// ends cleanly and it chooses again. A held, gliding or frozen pet only takes the new model when it is released.
    /// </summary>
    public void SetMovementMode(MovementMode mode)
    {
        if (mode == _sim.Mode) return;
        ClearPrankPin(); // ADR-0018
        _sim.SetMode(mode);
        _perch = null;
        if (_frozen || Phase is AgentPhase.Held or AgentPhase.Frozen) return;
        var calm = Phase is AgentPhase.Resting or AgentPhase.Stunned && _sim.State == MotionState.Grounded;
        _sim.SetWalkIntent(0);
        _sim.Place(_sim.Cx, _sim.FeetY);
        if (calm && _sim.State == MotionState.Grounded) return;
        Reset();
    }

    /// <summary>True when the current move arrived: a free-roam goal walk by its goal, any other walk by its target x.</summary>
    private bool Reached() => FreeRoaming && (_sim.HasFreeGoal || _sim.FreeGoalReached)
        ? _sim.FreeGoalReached
        : _walkDir > 0 ? _sim.Cx >= _target : _sim.Cx <= _target;

    private FreeBounds? FreeBoundsHere() =>
        FreeRoam.AreaFor(_sim.World, _sim.Cx, _sim.FeetY, _sim.SizePx) is { } a ? FreeRoam.BoundsIn(a, _sim.SizePx) : null;

    private double BodyCentreY => _sim.FeetY - _sim.SizePx / 2.0;

    /// <summary>Selection context without walls, hops or window tops: room is the horizontal room inside the work area.</summary>
    private SelectionContext BuildFreeContext()
    {
        var scale = _sim.Scale;
        double left = 0, right = 0;
        if (FreeBoundsHere() is { } b)
        {
            left = Math.Clamp((_sim.Cx - b.MinCx) / scale, 0, RoomLimitArt);
            right = Math.Clamp((b.MaxCx - _sim.Cx) / scale, 0, RoomLimitArt);
        }
        var food = PropHint(_food, EatStandOffArt, null);
        var home = PropHint(_home, HomeStandOffArt, null);
        var play = PropHint(_play, PlayStandOffArt, null);
        var chase = default(ApproachHint);
        if (_cursor is { ChaseAllowed: true } c && double.IsFinite(c.X) && _sim.State == MotionState.Grounded
            && Activity != PetActivity.Napping && !_frozen && Phase != AgentPhase.Crouching)
        {
            var (dx, dy) = CursorOffset(c);
            var dist = Math.Sqrt(dx * dx + dy * dy) / scale;
            chase = new ApproachHint(true, dx < 0 ? -1 : 1, Math.Max(0, dist - CursorFollow.StopShortArt));
        }
        return new SelectionContext(left, right, 0, 0, _now >= _noSleepUntil, _previous, 0, 0,
            _bias, food, home, chase, Activity == PetActivity.Napping ? 0 : _lookDirection, _durationScale, play);
    }

    /// <summary>Offset from the body centre to the cursor; a target without a Y is treated as level with the pet.</summary>
    private (double Dx, double Dy) CursorOffset(CursorTarget c)
    {
        var cy = c.Y is { } y && double.IsFinite(y) ? y : BodyCentreY;
        return (c.X - _sim.Cx, cy - BodyCentreY);
    }

    /// <summary>Where the pet stands beside a prop: on its own side, stand-off art px from the prop centre, at the prop's feet line.</summary>
    private (double Cx, double FeetY) PropStandPoint(PropTarget p, double standOffArt)
    {
        var side = p.Cx - _sim.Cx < 0 ? -1 : 1;
        return (p.Cx - side * standOffArt * _sim.Scale, p.FeetY);
    }

    /// <summary>Any prop in the same work area is reachable on foot; one on another monitor is not offered.</summary>
    private ApproachHint FreePropHint(PropTarget p, double standOffArt)
    {
        if (!FreeRoam.SameArea(_sim.World, _sim.Cx, _sim.FeetY, p.Cx, p.FeetY, _sim.SizePx)) return default;
        var (sx, sy) = PropStandPoint(p, standOffArt);
        var (gx, gy) = _sim.ClampFree(sx, sy);
        var dx = gx - _sim.Cx;
        var dy = gy - _sim.FeetY;
        return new ApproachHint(true, p.Cx - _sim.Cx < 0 ? -1 : 1, Math.Sqrt(dx * dx + dy * dy) / _sim.Scale);
    }

    /// <summary>Starts (or retargets) a straight walk to the prop's stand point; faces the way it walks, or the prop when the move is vertical.</summary>
    private void GoToProp(PropTarget? prop, double standOffArt, double speedArt)
    {
        if (prop is not { } p) return;
        var (gx, gy) = PropStandPoint(p, standOffArt);
        GoTo(gx, gy, speedArt, p.Cx);
    }

    /// <summary>
    /// A walk steeper than this (sideways part under a quarter of the up/down part, about 76 degrees) is "mostly vertical":
    /// the side-view sprite keeps the facing it had instead of turning for a small sideways drift.
    /// </summary>
    internal const double SteepWalkSideRatio = 0.25;

    /// <summary>
    /// Starts (or retargets) a straight walk. It faces the way it walks; a mostly vertical walk (or a cursor straight above)
    /// keeps the last facing, unless <paramref name="faceX"/> names something to look at (a prop beside the stand point).
    /// </summary>
    private void GoTo(double x, double feetY, double speedArt, double? faceX = null)
    {
        _sim.SetFreeGoal(x, feetY, speedArt);
        var goal = _sim.FreeGoal ?? (x, feetY);
        // A small dead zone, and the steepness rule, keep the sprite from flipping back and forth on a sideways drift.
        var turn = CursorFollow.LookDeadZoneArt * _sim.Scale;
        var dx = goal.Cx - _sim.Cx;
        var dy = goal.FeetY - _sim.FeetY;
        if (Math.Abs(dx) >= Math.Max(turn, Math.Abs(dy) * SteepWalkSideRatio)) _facingLeft = dx < 0;
        else if (faceX is { } fx && Math.Abs(fx - _sim.Cx) >= turn) _facingLeft = fx < _sim.Cx;
        _walkDir = _facingLeft ? -1 : 1;
        _target = goal.Cx;
    }

    /// <summary>Free-roam starts for the moving plans; false hands the plan to the shared switch (rests, props, icon play).</summary>
    private bool StartFreePlan(BehaviorPlan plan)
    {
        switch (plan.Kind)
        {
            case Behavior.Walk:
            case Behavior.Run:
                BeginFreeWander(plan.Kind == Behavior.Run, plan.Direction, plan.DistanceArt);
                return true;
            case Behavior.Jump:
                // Nothing to jump onto on the whole desktop: a jump choice becomes an ordinary walk.
                BeginFreeWander(false, plan.Direction,
                    BehaviorSelector.WalkMinArt + _rng.NextDouble() * (BehaviorSelector.WalkMaxArt - BehaviorSelector.WalkMinArt));
                return true;
            case Behavior.Chase when !plan.ViaReach && !plan.ViaWall:
                _chase = true;
                _chaseEnd = _now + Math.Min(plan.Duration.TotalSeconds, CursorFollow.ChaseMaxSeconds);
                if (_cursor is { } c) SteerChase(c);
                Phase = AgentPhase.Walking;
                SetAnim("walk");
                return true;
            case Behavior.Climb:
            case Behavior.Reach:
            case Behavior.Chase:
                // Never offered in this mode (no walls or window tops); a forced plan rests instead.
                EnterRest("idle", 2 + _rng.NextDouble() * 4);
                return true;
            default:
                return false;
        }
    }

    private void BeginFreeWander(bool run, int dir, double distanceArt)
    {
        // Sometimes a walk ends on a nearby desktop icon instead (see PetAgent.IconRest.cs).
        if (!run && TryBeginIconRestWalk()) return;
        // ... or on the top edge of an open window (see PetAgent.WindowRest.cs).
        if (!run && TryBeginWindowRestWalk()) return;
        var scale = _sim.Scale;
        var dest = FreeBoundsHere() is { } b
            ? FreeRoam.PickDestination(b, _sim.Cx, _sim.FeetY, dir, distanceArt * scale, FreeRoam.MinWanderArt * scale, _rng)
            : null;
        if (dest is not { } d)
        {
            EnterRest("idle", 2 + _rng.NextDouble() * 4);
            return;
        }
        _sim.SetWalkIntent(0);
        var (anim, speed) = run ? ("run", BehaviorSelector.RunSpeedArt) : FreeGait(d.FeetY);
        GoTo(d.Cx, d.FeetY, speed);
        Phase = run ? AgentPhase.Running : AgentPhase.Walking;
        SetAnim(anim);
    }

    /// <summary>ADR 0023: a flyer's wander or window-rest trip that climbs or drops more than a body flies or glides it.</summary>
    private (string Anim, double SpeedArt) FreeGait(double goalFeetY)
    {
        if (CanFly)
        {
            var rise = _sim.FeetY - goalFeetY;
            if (rise > _sim.SizePx) return ("fly", FlyUpSpeedArt);
            if (-rise > _sim.SizePx) return ("glide", GlideSpeedArt);
        }
        return ("walk", BehaviorSelector.WalkSpeedArt);
    }

    /// <summary>Heads for the cursor: the body centre goes to the cursor point (clamped into the work area).</summary>
    private void SteerChase(CursorTarget c)
    {
        var (dx, dy) = CursorOffset(c);
        GoTo(_sim.Cx + dx, _sim.FeetY + dy, BehaviorSelector.WalkSpeedArt);
    }

    /// <summary>
    /// 2D cursor chase: re-reads the target every tick; ends on stop-short (arrival), at the clamped goal (cursor over the
    /// taskbar), after 8 s, at an edge, or when the target is lost or no longer chaseable.
    /// </summary>
    private void TickFreeChase(StepResult r)
    {
        var stop = _now >= _chaseEnd || (r.Events & SimEvents.HitWall) != 0
            || _cursor is not { ChaseAllowed: true } c || !double.IsFinite(c.X);
        var arrived = false;
        if (!stop)
        {
            var (dx, dy) = CursorOffset(_cursor!.Value);
            if (Math.Sqrt(dx * dx + dy * dy) <= CursorFollow.StopShortArt * _sim.Scale || _sim.FreeGoalReached)
            {
                stop = true;
                arrived = true;
            }
            else
            {
                SteerChase(_cursor.Value);
            }
        }
        if (!stop) return;
        _sim.SetWalkIntent(0);
        _save = true;
        if (arrived)
        {
            _arrival = true;
            if (_pounceAnim is { } pose)
            {
                _pounceAnim = null;
                _chase = false;
                _runAway = false;
                BeginStun(PounceStunSeconds, pose);
                return;
            }
        }
        StartNext();
    }

    /// <summary>A plain drop (no throw) on the whole desktop: the pet stays where it was let go (clamped into the work area).</summary>
    private void DropInPlace()
    {
        ClearReactions();
        _sim.SetWalkIntent(0);
        _sim.Place(_sim.Cx, _sim.FeetY);
        _previous = null;
        _save = true;
        BeginStun(StunSeconds, "idle");
    }
}
