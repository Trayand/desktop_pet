namespace DesktopPet.Core;

/// <summary>
/// ADR 0023: flying. A winged species (<see cref="SpeciesTraits.Fly"/>) standing on a floor now and then flies up to the top of
/// an open window, rests and plays there, and glides back down. Every unthrown fall of a flyer is a glide too. Taskbar and
/// windows only; the whole desktop has no gravity (it only picks the fly and glide clips, see PetAgent.FreeRoam.cs).
/// </summary>
public sealed partial class PetAgent
{
    public const double FlightChance = 0.25, FlightGapSeconds = 240, FirstFlightDelaySeconds = 60, FlightMaxSeconds = 15;
    public const double FlyUpSpeedArt = 120, GlideSpeedArt = 80;
    public const double PerchMinSeconds = 30, PerchMaxSeconds = 90;

    /// <summary>A top less than this (art px) above the pet is left to the hop.</summary>
    public const double MinFlyRiseArt = 48;

    private const double GlideRunPerDrop = 0.6, GlideRunMinArt = 40, GlideRunMaxArt = 360;

    private WindowRestSpot? _flightSpot;
    private WindowRestSpot? _perch;
    private double _perchUntil;
    private double _flightEnd;
    private double _nextFlightAt = FirstFlightDelaySeconds;
    private bool _glideBlocked;
    private bool _glideOntoWindows; // this glide may land on a window top (the user let the pet go above it)
    private double _jumpFromFeetY = double.NaN;

    public bool CanFly => _selector.Traits.Fly > 0;

    /// <summary>False while the pets are busy with toys or a prank: no flight starts then (set by the controller every tick).</summary>
    public bool FlightsAllowed { get; set; } = true;

    /// <summary>ADR 0026, the "Pets go up onto windows" setting (set by the controller every tick). Off: no flight starts, a perched pet glides down at its next choice and a flight in progress turns into a glide. Slice 5 (window climbs) checks it too.</summary>
    public bool ReachWindows { get; set; } = true;

    /// <summary>True from a landing on a window top (after a flight) until the pet is back on a floor or handled.</summary>
    public bool Perched => _perch is not null;

    /// <summary>The window spot this pet is flying to or perched on (its claim); null otherwise.</summary>
    public WindowRestSpot? PerchClaim
    {
        get
        {
            if (Phase == AgentPhase.FlyUp) return _flightSpot;
            if (Phase == AgentPhase.WindowClimb) return _wc?.Spot; // ADR 0029: a climb claims its top spot too
            return _perch is { } s && _sim.SupportSurfaceId == s.WindowId
                && Math.Abs(_sim.Cx - s.Cx) <= WindowRest.HoldTolPx && Math.Abs(_sim.FeetY - s.FeetY) <= WindowRest.HoldTolPx
                ? s : null;
        }
    }

    /// <summary>Counts landings on a perch (the caller logs a change; no window id or position is kept here).</summary>
    public int PerchCount { get; private set; }

    /// <summary>Rolls a flight for a walk. Draws nothing from the random source unless the pet could fly right now.</summary>
    private bool TryBeginFlight()
    {
        if (!CanFly || FreeRoaming || !FlightsAllowed || !ReachWindows || _settled || _restOnly || _frozen) return false;
        if (_sim.State != MotionState.Grounded || _sim.SupportSurfaceId is not null || _now < _nextFlightAt) return false;
        if (Activity != PetActivity.None || _homeNapSeconds > 0 || (AnswersFood && _food is not null) || _bowlSpot is not null
            || _visitSpot is not null || InCursorPrank || _toyStage != ToyPlayStage.None) return false;
        if (WindowRestTakenByOthers is not { } others) return false;
        var chance = Math.Clamp(FlightChance * _selector.Traits.Fly * (_bias?.JumpMultiplier ?? 1), 0, 0.5);
        if (_rng.NextDouble() >= chance) return false;
        if (WindowRest.Pick(_sim.World.Surfaces, _sim.World, _sim.Cx, _sim.FeetY, _sim.SizePx, _sim.BodyWidthPx, _sim.Scale,
                others(), _rng, MinFlyRiseArt * _sim.Scale) is not { } spot) return false;
        _sim.SetWalkIntent(0);
        if (!_sim.BeginFlight(spot.Cx, spot.FeetY, FlyUpSpeedArt)) return false;
        _nextFlightAt = _now + FlightGapSeconds;
        _flightSpot = spot;
        _flightEnd = _now + FlightMaxSeconds;
        Phase = AgentPhase.FlyUp;
        SetAnim("fly");
        FaceFlightGoal(spot.Cx);
        return true;
    }

    private void FaceFlightGoal(double cx)
    {
        if (Math.Abs(cx - _sim.Cx) >= 1) _facingLeft = cx < _sim.Cx;
    }

    private void TickFlyUp(StepResult r)
    {
        switch (_sim.State)
        {
            case MotionState.Flying:
                if (_now < _flightEnd && ReachWindows) return;
                _flightSpot = null; // ADR 0026: switched off in flight (or timed out): glide down from where it is
                _visitFlying = false;
                _sim.EndFlight();
                EnterFalling();
                return;
            case MotionState.Grounded:
                if (_flightSpot is { } s && _sim.SupportSurfaceId == s.WindowId)
                {
                    if (_visitFlying) BeginVisitPerch(s);
                    else BeginPerch(s);
                }
                else StartNext();
                return;
            case MotionState.Airborne:
                _visitFlying = false;
                if ((r.Events & SimEvents.HitWall) != 0) _glideBlocked = true; // left the work areas: an ordinary fall
                EnterFalling();
                return;
        }
    }

    /// <summary>
    /// ADR 0028: true when this flyer, standing on a floor, could fly to the peek spot on a window's top: the switch is on and the
    /// spot passes the window-rest rules (<see cref="WindowRest.Fit"/>). Draws no random number.
    /// </summary>
    private bool CanFlyToPeek(PropTarget spot) => PeekFlightSpot(spot) is not null;

    private WindowRestSpot? PeekFlightSpot(PropTarget spot)
    {
        if (!CanFly || FreeRoaming || !FlightsAllowed || !ReachWindows || _settled || _restOnly || _frozen) return null;
        if (spot.SurfaceId is not { } window || _sim.State != MotionState.Grounded || _sim.SupportSurfaceId is not null) return null;
        if (WindowRestTakenByOthers is not { } others) return null;
        return WindowRest.Fit(_sim.World.Surfaces, _sim.World, window, spot.Cx, spot.FeetY, _sim.Cx, _sim.FeetY, _sim.SizePx,
            _sim.BodyWidthPx, _sim.Scale, others(), MinFlyRiseArt * _sim.Scale);
    }

    /// <summary>Starts the peek flight (a flight that ends in the visit sit instead of an ordinary perch rest).</summary>
    private bool BeginVisitFlight(PropTarget target)
    {
        if (PeekFlightSpot(target) is not { } spot) return false;
        _sim.SetWalkIntent(0);
        if (!_sim.BeginFlight(spot.Cx, spot.FeetY, FlyUpSpeedArt)) return false;
        _flightSpot = spot;
        _flightEnd = _now + FlightMaxSeconds;
        _visitFlying = true;
        Phase = AgentPhase.FlyUp;
        SetAnim("fly");
        FaceFlightGoal(spot.Cx);
        return true;
    }

    /// <summary>Arrived on the window top for a peek: perch for exactly the visit's sit, then the ordinary glide-down.</summary>
    private void BeginVisitPerch(WindowRestSpot spot)
    {
        _visitFlying = false;
        _flightSpot = null;
        _perch = spot;
        _perchUntil = _now + _visitSitSeconds;
        PerchCount++;
        ArriveAtVisit();
    }

    private void BeginPerch(WindowRestSpot spot)
    {
        _flightSpot = null;
        _perch = spot;
        _perchUntil = _now + PerchMinSeconds + _rng.NextDouble() * (PerchMaxSeconds - PerchMinSeconds);
        PerchCount++;
        _save = true;
        EnterOrdinaryRest();
    }

    /// <summary>A hungry or called pet does not sit on a window until the request expires: the perch ends now.</summary>
    private void EndPerchWhenNeeded()
    {
        if (_perch is null || Phase != AgentPhase.Resting || Activity != PetActivity.None) return;
        if ((AnswersFood && _food is not null) || _homeNapSeconds > 0 || _bowlSpot is not null) _perchUntil = _restEnd = _now;
    }

    /// <summary>True when an unthrown fall should be a glide. A window top just below is landed on instead of glided past.</summary>
    private bool ShouldGlide()
    {
        if (!CanFly || FreeRoaming || _frozen || _glideBlocked || _sim.State != MotionState.Airborne || _sim.Thrown) return false;
        return _sim.World.SurfaceFloorBelow(_sim.Cx, _sim.FeetY, FlightFloorTol) is not { } top || top.Y - _sim.FeetY >= _sim.SizePx / 2.0;
    }

    private double FlightFloorTol => PhysicsTuning.Default.FloorTolArt * _sim.Scale;

    /// <summary>
    /// Glides to the work-area floor ahead; with <paramref name="ontoWindows"/> (a slow release by the user) to the first window top
    /// below the pet instead, if there is one. False (nothing changes) when there is no floor or the landing is only a little way down.
    /// </summary>
    private bool BeginGlideDown(bool ontoWindows = false)
    {
        var w = _sim.World;
        if (FreeRoam.AreaFor(w, _sim.Cx, _sim.FeetY, _sim.SizePx) is not { } area) return false;
        var bounds = FreeRoam.BoundsIn(area, _sim.SizePx);
        if (w.FloorBelow(_sim.Cx, _sim.FeetY, FlightFloorTol) is not { } below) return false;
        var window = ontoWindows ? WindowTopBelow(_sim.Cx, below) : null;
        var drop = (window?.Y ?? below) - _sim.FeetY;
        if (drop < _sim.SizePx / 2.0) return false;

        var run = Math.Clamp(GlideRunPerDrop * drop, GlideRunMinArt * _sim.Scale, GlideRunMaxArt * _sim.Scale);
        var dir = _facingLeft ? -1 : 1;
        var ahead = dir < 0 ? _sim.Cx - bounds.MinCx : bounds.MaxCx - _sim.Cx;
        var back = dir < 0 ? bounds.MaxCx - _sim.Cx : _sim.Cx - bounds.MinCx;
        if (ahead < run / 2 && back > ahead) dir = -dir;
        var x = bounds.ClampCx(_sim.Cx + dir * run);
        double floor;
        if (window is { } top)
        {
            var half = _sim.BodyWidthPx / 2.0;
            if (top.X1 - top.X0 >= 2 * half) x = bounds.ClampCx(Math.Clamp(x, top.X0 + half, top.X1 - half));
            else x = _sim.Cx;
            floor = top.Y;
        }
        else if (w.FloorBelow(x, _sim.FeetY, FlightFloorTol) is { } ground) floor = ground;
        else return false;
        _sim.SetWalkIntent(0);
        if (!_sim.BeginFlight(x, floor, GlideSpeedArt)) return false;
        _flightEnd = _now + FlightMaxSeconds;
        _glideOntoWindows = ontoWindows;
        Phase = AgentPhase.GlideDown;
        SetAnim("glide");
        FaceFlightGoal(x);
        return true;
    }

    /// <summary>The highest window top under x that is above the floor, or null.</summary>
    private SurfaceSegment? WindowTopBelow(double x, double floor)
    {
        if (_sim.World.SurfaceFloorBelow(x, _sim.FeetY, FlightFloorTol) is not { } top || top.Y >= floor) return null;
        var xi = (int)Math.Floor(x);
        foreach (var s in _sim.World.Surfaces)
            if (s.Id == top.Id && s.Y == top.Y && xi >= s.X0 && xi < s.X1) return s;
        return null;
    }

    private void TickGlideDown(StepResult r)
    {
        switch (_sim.State)
        {
            case MotionState.Flying:
                if (_now < _flightEnd) return;
                _sim.EndFlight();
                _glideBlocked = true;
                EnterFalling();
                return;
            case MotionState.Grounded:
                _perch = null;
                _glideBlocked = false;
                _stunEnd = _now + StunSeconds;
                _noSleepUntil = _now + NoSleepAfterLandingSeconds;
                _save = true;
                Phase = AgentPhase.Stunned;
                SetAnim(FreeRoaming || !ExpressiveEnabled ? "idle" : "land");
                return;
            case MotionState.Airborne:
                // Left the work areas, or the floor moved: an ordinary fall. A window that vanished just before the landing
                // is not that: the glide goes on down.
                _glideBlocked = !(_glideOntoWindows && (r.Events & SimEvents.FlightArrived) != 0);
                EnterFalling();
                return;
        }
    }

    /// <summary>
    /// Called after the window tops were re-read (the controller's existing, debounced refresh; no polling of its own). A flight
    /// follows its window's visible top, or becomes a glide when nothing there can hold the pet any more.
    /// </summary>
    public void RevalidateFlight()
    {
        if (_sim.State != MotionState.Flying || _sim.FlightGoal is not { } goal) return;
        if (Phase == AgentPhase.GlideDown)
        {
            if (_sim.World.FloorBelow(goal.Cx, _sim.FeetY, FlightFloorTol) is { } floor)
            {
                if (_glideOntoWindows) floor = WindowTopBelow(goal.Cx, floor)?.Y ?? floor;
                if (floor != goal.FeetY) _sim.RetargetFlight(goal.Cx, floor);
                return;
            }
            _sim.EndFlight();
            _glideBlocked = true;
            EnterFalling();
            return;
        }
        if (Phase != AgentPhase.FlyUp || _flightSpot is not { } spot) return;
        if (WindowRest.StillHolds(_sim.World.Surfaces, spot, _sim.BodyWidthPx)) return;
        if (MovedSpot(spot) is { } moved)
        {
            _flightSpot = moved;
            _sim.RetargetFlight(moved.Cx, moved.FeetY);
            FaceFlightGoal(moved.Cx);
            return;
        }
        _visitFlying = false;
        _sim.EndFlight();
        EnterFalling();
    }

    /// <summary>The nearest spot on a visible top piece of the same window that still takes the pet inside its work area.</summary>
    private WindowRestSpot? MovedSpot(WindowRestSpot spot)
    {
        if (FreeRoam.AreaFor(_sim.World, _sim.Cx, _sim.FeetY, _sim.SizePx) is not { } area) return null;
        var bounds = FreeRoam.BoundsIn(area, _sim.SizePx);
        var half = _sim.BodyWidthPx / 2.0 + WindowRest.EdgeMarginArt * _sim.Scale;
        WindowRestSpot? best = null;
        var bestDistance = double.MaxValue;
        foreach (var s in _sim.World.Surfaces)
        {
            if (s.Id != spot.WindowId || s.Y < bounds.MinFeetY || s.Y > bounds.MaxFeetY) continue;
            var lo = Math.Max(s.X0 + half, bounds.MinCx);
            var hi = Math.Min(s.X1 - half, bounds.MaxCx);
            if (hi < lo) continue;
            var x = Math.Clamp(spot.Cx, lo, hi);
            var distance = Math.Abs(x - spot.Cx) + Math.Abs(s.Y - spot.FeetY);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = new WindowRestSpot(s.Id, x, s.Y);
        }
        return best;
    }

    /// <summary>A flyer that jumped off a window top and is now more than a body below its takeoff.</summary>
    private bool FellPastTakeoff => CanFly && _sim.State == MotionState.Airborne && _sim.Vy > 0 && _sim.FeetY - _jumpFromFeetY > _sim.SizePx;

    private bool JumpFromTakeoff(int dir)
    {
        _jumpFromFeetY = _sim.FeetY;
        return _sim.Jump(dir);
    }
}
