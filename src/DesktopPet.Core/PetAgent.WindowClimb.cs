namespace DesktopPet.Core;

/// <summary>
/// ADR 0029: window climb. A climber (<see cref="SpeciesTraits.WindowClimb"/>) standing on a work-area floor now and then, instead of
/// a walk, walks to the side of an open window, climbs the outside of that side and steps onto the top. The climb is the same
/// goal-directed motion as a flight (<see cref="MotionState.Flying"/>), drawn with the climb clips. Taskbar and windows only, and
/// only with <see cref="ReachWindows"/> on. The window sides come from <see cref="WindowEdges"/> (set at the controller's debounced
/// surface refresh); a window that moves, closes or gets covered mid-climb makes the pet let go and fall.
/// </summary>
public sealed partial class PetAgent
{
    public const double WindowClimbChance = 0.25, WindowClimbGapSeconds = 240, FirstWindowClimbDelaySeconds = 60;
    public const double WindowClimbSpeedArt = 60, WindowTopStepSpeedArt = 45, WindowClimbStageCapSeconds = 300;

    /// <summary>A top less than this (art px) above the floor is left to the hop.</summary>
    public const double WindowClimbMinRiseArt = 48;

    /// <summary>The walk from where the pet stands to the foot of the side is at most this long (art px).</summary>
    public const double WindowClimbMaxApproachArt = 600;

    private enum WindowClimbStage { Approach, Up, Step }

    private sealed record WindowClimbPlan(long Id, WallSide Side, int EdgeX, int TopY, double NeedClearY, double ClimbCx, int Dir, WindowRestSpot Spot);

    private WindowClimbPlan? _wc;
    private WindowClimbStage _wcStage;
    private double _wcEnd;
    private double _nextWindowClimbAt = FirstWindowClimbDelaySeconds;
    private IReadOnlyList<WindowEdge> _edges = Array.Empty<WindowEdge>();

    public bool CanWindowClimb => _selector.Traits.WindowClimb > 0;

    /// <summary>True from the walk to the foot of a window side until the pet stands on the top (or let go).</summary>
    public bool WindowClimbing => Phase == AgentPhase.WindowClimb;

    /// <summary>Counts finished window climbs (the caller logs a change; no window id or position is kept here).</summary>
    public int WindowClimbCount { get; private set; }

    /// <summary>The window sides of the open windows, replaced at each surface refresh (a copy of the reference only).</summary>
    public void SetWindowEdges(IReadOnlyList<WindowEdge>? edges) => _edges = edges ?? Array.Empty<WindowEdge>();

    /// <summary>Rolls a window climb for a walk. Draws nothing from the random source unless the pet could climb a window right now.</summary>
    private bool TryBeginWindowClimb()
    {
        if (!CanWindowClimb || FreeRoaming || !FlightsAllowed || !ReachWindows || _settled || _restOnly || _frozen) return false;
        if (_sim.State != MotionState.Grounded || _sim.SupportSurfaceId is not null || _now < _nextWindowClimbAt) return false;
        if (Activity != PetActivity.None || _homeNapSeconds > 0 || (AnswersFood && _food is not null) || _bowlSpot is not null
            || _visitSpot is not null || InCursorPrank || _toyStage != ToyPlayStage.None) return false;
        if (WindowRestTakenByOthers is not { } others || _edges.Count == 0) return false;
        var chance = Math.Clamp(WindowClimbChance * _selector.Traits.WindowClimb * (_bias?.JumpMultiplier ?? 1), 0, 0.5);
        if (_rng.NextDouble() >= chance) return false;
        var plans = CandidateClimbs(others().ToList());
        if (plans.Count == 0) return false;
        var plan = plans[_rng.Next(plans.Count)];
        _nextWindowClimbAt = _now + WindowClimbGapSeconds;
        _wc = plan;
        _sim.SetWalkIntent(0);
        if (Math.Abs(plan.ClimbCx - _sim.Cx) <= 2 * _sim.Scale)
        {
            BeginClimbUp(plan);
            return true;
        }
        _wcStage = WindowClimbStage.Approach;
        _wcEnd = _now + StageSeconds(plan.ClimbCx, _sim.FeetY, BehaviorSelector.WalkSpeedArt);
        _facingLeft = plan.Dir < 0;
        _sim.SetWalkIntent(plan.Dir * BehaviorSelector.WalkSpeedArt);
        Phase = AgentPhase.WindowClimb;
        SetAnim("walk");
        return true;
    }

    private List<WindowClimbPlan> CandidateClimbs(List<WindowRestSpot> claims)
    {
        var plans = new List<WindowClimbPlan>();
        var w = _sim.World;
        var size = _sim.SizePx;
        var bw = _sim.BodyWidthPx;
        var scale = _sim.Scale;
        var floorY = _sim.FeetY;
        if (FreeRoam.AreaFor(w, _sim.Cx, floorY, size) is not { } area) return plans;
        var bounds = FreeRoam.BoundsIn(area, size);
        var half = bw / 2.0 + WindowRest.EdgeMarginArt * scale;
        var minTop = Math.Max(WindowRest.MinTopArt * scale, 2 * half);
        var maxRise = ReachPlanner.HeightMargin * _sim.JumpHeightPx;
        foreach (var e in _edges)
        {
            if (floorY - e.Top < WindowClimbMinRiseArt * scale || e.Top < bounds.MinFeetY || e.Top > bounds.MaxFeetY) continue;
            var bottomY = Math.Min(e.Bottom, floorY);
            if (floorY - bottomY > maxRise) continue; // the foot of the side must be within hop reach of the floor
            foreach (var side in new[] { WallSide.Left, WallSide.Right })
            {
                if (e.ClearBottom(side) < bottomY) continue; // another window covers the side strip
                var climbCx = side == WallSide.Left ? e.Left - bw / 2.0 : e.Right + bw / 2.0;
                if (!w.CoversBody(climbCx, floorY, bw, size) || !w.CoversBody(climbCx, e.Top, bw, size)) continue;
                var dist = Math.Abs(climbCx - _sim.Cx);
                var dir = climbCx < _sim.Cx ? -1 : 1;
                if (dist > WindowClimbMaxApproachArt * scale || w.FreeRun(_sim.Cx, floorY, bw, size, dir, dist) < dist - 2) continue;
                if (CornerSpot(e, side, half, minTop, bounds, area) is not { } spot) continue;
                if (claims.Any(o => WindowRest.Overlaps(o, spot, size))) continue;
                plans.Add(new WindowClimbPlan(e.Id, side, e.X(side), e.Top, bottomY, climbCx, dir, spot));
            }
        }
        return plans;
    }

    /// <summary>Where the pet stands on the top after the step: the visible top piece at the corner, wide enough to stand on, inside the work area.</summary>
    private WindowRestSpot? CornerSpot(WindowEdge e, WallSide side, double half, double minTop, FreeBounds bounds, PxRect area)
    {
        foreach (var s in _sim.World.Surfaces)
        {
            if (s.Id != e.Id || Math.Abs(s.Y - e.Top) > WindowRest.HoldTolPx || s.X1 - s.X0 < minTop) continue;
            if (side == WallSide.Left ? s.X0 > e.Left + 1 : s.X1 < e.Right - 1) continue; // the corner itself must be visible
            var cx = side == WallSide.Left ? s.X0 + half : s.X1 - half;
            if (s.Y < bounds.MinFeetY || s.Y > bounds.MaxFeetY || cx < bounds.MinCx || cx > bounds.MaxCx) continue;
            if (FreeRoam.AreaFor(_sim.World, cx, s.Y, _sim.SizePx) != area) continue;
            return new WindowRestSpot(s.Id, cx, s.Y);
        }
        return null;
    }

    /// <summary>True while the window still shows the side strip down to the pet and a standable top piece at the corner.</summary>
    private bool WindowClimbHolds(WindowClimbPlan p)
    {
        var edgeOk = false;
        foreach (var e in _edges)
            if (e.Id == p.Id && Math.Abs(e.X(p.Side) - p.EdgeX) <= 1 && Math.Abs(e.Top - p.TopY) <= 1
                && e.ClearBottom(p.Side) >= Math.Min(p.NeedClearY, _sim.FeetY)) { edgeOk = true; break; }
        return edgeOk && WindowRest.StillHolds(_sim.World.Surfaces, p.Spot, _sim.BodyWidthPx);
    }

    private void BeginClimbUp(WindowClimbPlan p)
    {
        _sim.SetWalkIntent(0);
        if (!_sim.BeginFlight(p.ClimbCx, p.TopY, WindowClimbSpeedArt)) { AbortWindowClimb(); return; }
        _wcStage = WindowClimbStage.Up;
        _wcEnd = _now + StageSeconds(p.ClimbCx, p.TopY, WindowClimbSpeedArt);
        _facingLeft = p.Side == WallSide.Right; // faces the wall
        Phase = AgentPhase.WindowClimb;
        SetAnim("climb");
    }

    private void TickWindowClimb(StepResult r)
    {
        if (_wc is not { } p || FreeRoaming || !ReachWindows || _now >= _wcEnd) { AbortWindowClimb(); return; }
        switch (_wcStage)
        {
            case WindowClimbStage.Approach:
            {
                if (_sim.State != MotionState.Grounded || _sim.SupportSurfaceId is not null) { AbortWindowClimb(); return; }
                var arrived = p.Dir * (p.ClimbCx - _sim.Cx) <= WallContactPx;
                if (!arrived && (r.Events & SimEvents.HitWall) != 0) { AbortWindowClimb(); return; }
                if (!arrived) return;
                if (!WindowClimbHolds(p)) { AbortWindowClimb(); return; }
                BeginClimbUp(p);
                return;
            }
            case WindowClimbStage.Up:
                if (_sim.State == MotionState.Flying) return;
                if ((r.Events & SimEvents.FlightArrived) == 0 || !WindowClimbHolds(p)) { AbortWindowClimb(); return; } // corner covered: drop
                if (!_sim.BeginFlight(p.Spot.Cx, p.Spot.FeetY, WindowTopStepSpeedArt)) { AbortWindowClimb(); return; }
                _wcStage = WindowClimbStage.Step;
                _wcEnd = _now + StageSeconds(p.Spot.Cx, p.Spot.FeetY, WindowTopStepSpeedArt);
                _facingLeft = p.Side == WallSide.Right;
                SetAnim("climb_top");
                return;
            case WindowClimbStage.Step:
                if (_sim.State == MotionState.Flying) return;
                if (_sim.State == MotionState.Grounded && _sim.SupportSurfaceId == p.Id) { FinishWindowClimb(p); return; }
                AbortWindowClimb();
                return;
        }
    }

    /// <summary>Time allowed for one stage: the straight-line trip at its speed, times 1.5, plus 5 s, never more than the cap (nothing can hang).</summary>
    private double StageSeconds(double goalCx, double goalFeetY, double speedArt)
    {
        var dist = Math.Sqrt((goalCx - _sim.Cx) * (goalCx - _sim.Cx) + (goalFeetY - _sim.FeetY) * (goalFeetY - _sim.FeetY));
        var speed = speedArt * _sim.SpeedScale * _sim.Scale;
        return speed > 0 ? Math.Min(WindowClimbStageCapSeconds, dist / speed * 1.5 + 5) : WindowClimbStageCapSeconds;
    }

    /// <summary>On the top: the pet keeps its claim and a perch end time like a flyer, so it comes down at its next choice, on a request or when the switch goes off.</summary>
    private void FinishWindowClimb(WindowClimbPlan p)
    {
        _wc = null;
        WindowClimbCount++;
        BeginPerch(p.Spot);
    }

    /// <summary>Lets go: the pet stands where it is (on a floor) or falls normally.</summary>
    private void AbortWindowClimb()
    {
        _sim.SetWalkIntent(0);
        if (_sim.State == MotionState.Flying) _sim.EndFlight();
        _wc = null;
        if (_sim.State == MotionState.Grounded) EnterRest("idle", 2);
        else EnterFalling();
    }

    /// <summary>
    /// Called after the window tops and sides were re-read (the controller's existing, debounced refresh; no timer of its own). A window
    /// that moved, closed or got covered at the side or the corner makes a climbing pet let go and fall.
    /// </summary>
    public void RevalidateWindowClimb()
    {
        if (Phase != AgentPhase.WindowClimb || _wc is not { } p) return;
        if (!WindowClimbHolds(p)) AbortWindowClimb();
    }
}
