namespace DesktopPet.Core;

public enum MotionState { Grounded, Airborne, Held, Climbing, Frozen, Flying }

[Flags]
public enum SimEvents
{
    None = 0,
    Landed = 1,
    Bounced = 2,
    HitWall = 4,
    HitCeiling = 8,
    SteppedUp = 16,
    FellOff = 32,
    WallGrabbed = 64,
    ClimbCapReached = 128,
    ClimbFloorReached = 256,
    FlightArrived = 512,
}

public readonly record struct StepResult(SimEvents Events, int Substeps, WallSide? Wall, double ImpactSpeedArt);

/// <summary>
/// Deterministic fixed-step physics for one pet (D-09, D-10). World state is in double physical px;
/// tunables are authored in art px and multiplied by the current scale. No Win32, no clock.
/// </summary>
public sealed partial class PetSimulation
{
    private readonly PhysicsTuning _t;
    private double _acc;
    private double _walkArt;
    private double _climbVArt;
    private int _bounces;
    private bool _jumpFlight;

    public PetSimulation(PhysicsTuning tuning, WorldGeometry world, double scale, int sizePx, int bodyWidthPx)
    {
        _t = tuning;
        World = world;
        Scale = scale;
        SizePx = sizePx;
        BodyWidthPx = bodyWidthPx;
        State = MotionState.Airborne;
    }

    public double Cx { get; private set; }
    public double FeetY { get; private set; }
    public double Vx { get; private set; }
    public double Vy { get; private set; }
    public MotionState State { get; private set; }
    public ClimbableWall? Wall { get; private set; }
    public bool Thrown { get; private set; }
    public double Scale { get; private set; }
    public int SizePx { get; private set; }
    public int BodyWidthPx { get; private set; }
    public WorldGeometry World { get; private set; }

    public PxPoint TopLeft => new(
        (int)Math.Round(Cx - SizePx / 2.0, MidpointRounding.AwayFromZero),
        (int)Math.Round(FeetY - SizePx, MidpointRounding.AwayFromZero));

    public bool IsSupported => Mode == MovementMode.FreeRoam || SupportFloor() is not null;

    /// <summary>Id of the window top the pet stands on; null off windows or when a work-area floor supports it.</summary>
    public long? SupportSurfaceId
    {
        get
        {
            if (State != MotionState.Grounded || Mode == MovementMode.FreeRoam) return null;
            var tol = FloorTol;
            if (World.FloorBelow(Cx, FeetY, tol) is double wf && wf - FeetY <= tol) return null;
            if (World.SurfaceFloorBelow(Cx, FeetY, tol) is { } sf && sf.Y - FeetY <= tol) return sf.Id;
            return null;
        }
    }

    /// <summary>MOVE-04: carry a grounded pet with its window; refused if the destination body leaves the union.</summary>
    public bool Translate(int dx, int dy)
    {
        if (State != MotionState.Grounded || Mode == MovementMode.FreeRoam) return false;
        var nx = Cx + dx;
        var ny = FeetY + dy;
        if (!BodyCovered(nx, ny)) return false;
        Cx = nx;
        FeetY = ny;
        return true;
    }

    public void SetWorld(WorldGeometry world) => World = world;

    public void SetScale(double scale, int sizePx, int bodyWidthPx)
    {
        if (!double.IsFinite(scale) || scale <= 0) return;
        var ratio = scale / Scale;
        Vx *= ratio;
        Vy *= ratio;
        Scale = scale;
        SizePx = sizePx;
        BodyWidthPx = bodyWidthPx;
    }

    public void Place(double cx, double feetY)
    {
        if (!double.IsFinite(cx) || !double.IsFinite(feetY)) return;
        if (Mode == MovementMode.FreeRoam) (cx, feetY) = ClampFree(cx, feetY);
        ClearFreeGoal();
        _flight = null;
        Cx = cx;
        FeetY = feetY;
        Vx = 0;
        Vy = 0;
        _bounces = 0;
        _jumpFlight = false;
        Thrown = false;
        Wall = null;
        State = IsSupported ? MotionState.Grounded : MotionState.Airborne;
    }

    public void BeginHold()
    {
        State = MotionState.Held;
        _flight = null;
        Vx = 0;
        Vy = 0;
        Thrown = false;
        Wall = null;
        _bounces = 0;
        _jumpFlight = false;
    }

    public void SetHeldFeet(double cx, double feetY)
    {
        if (!double.IsFinite(cx) || !double.IsFinite(feetY)) return;
        Cx = cx;
        FeetY = feetY;
    }

    public void Release(double vxArt, double vyArt, bool thrown)
    {
        if (!double.IsFinite(vxArt)) vxArt = 0;
        if (!double.IsFinite(vyArt)) vyArt = 0;
        State = MotionState.Airborne;
        _flight = null;
        Vx = vxArt * Scale;
        Vy = vyArt * Scale;
        Thrown = thrown;
        Wall = null;
        _bounces = 0;
        _jumpFlight = false;
    }

    public bool Jump(int dir)
    {
        if (State != MotionState.Grounded || Mode == MovementMode.FreeRoam) return false;
        State = MotionState.Airborne;
        Vy = -JumpImpulseArt * Scale;
        Vx = Math.Sign(dir) * _t.JumpVxArt * Scale;
        _bounces = 0;
        _jumpFlight = true;
        _flight = null;
        Thrown = false;
        return true;
    }

    /// <summary>ADR 0027: the species' jump height multiplier (SpeciesTraits.JumpHeight); 1 is the plain jump.</summary>
    public double JumpHeightScale { get; set; } = 1;

    private double JumpImpulseArt => JumpHeightScale == 1 ? _t.JumpImpulseArt : _t.JumpImpulseArt * Math.Sqrt(JumpHeightScale);

    /// <summary>Apex height of a standing jump in physical px (continuous model).</summary>
    public double JumpHeightPx => JumpImpulseArt * JumpImpulseArt / (2 * _t.GravityArt) * Scale;

    /// <summary>Horizontal px travelled by a jump while the arc descends back through risePx above the takeoff
    /// height (JumpTravelPx(0) is the full-arc range); null when the rise is not finite, negative or above the apex.</summary>
    public double? JumpTravelPx(double risePx)
    {
        if (!double.IsFinite(risePx) || risePx < 0 || risePx > JumpHeightPx) return null;
        var v0 = JumpImpulseArt * Scale;
        var g = _t.GravityArt * Scale;
        var disc = Math.Max(0, v0 * v0 - 2 * g * risePx);
        var t = (v0 + Math.Sqrt(disc)) / g;
        return _t.JumpVxArt * Scale * t;
    }

    /// <summary>
    /// ADR-0012: while set, the airborne speed on each axis is held to this many physical px per second (a pet that grabbed the
    /// cursor in a jump floats down with it instead of dropping faster than the cursor may follow). Null: normal physics.
    /// </summary>
    public double? AirSpeedCapPx { get; set; }

    /// <summary>0.4.0: the species' pace (SpeciesTraits.Speed), applied to every walk, run and free-roam goal.</summary>
    public double SpeedScale { get; set; } = 1;

    public void SetWalkIntent(double vxArt)
    {
        _walkArt = double.IsFinite(vxArt) ? vxArt * SpeedScale : 0;
        ClearFreeGoal();
    }

    /// <summary>ADR-0018: stop on the spot. Drops the slide a stopped walk would otherwise keep; only for a grounded pet.</summary>
    public void Halt()
    {
        SetWalkIntent(0);
        if (State != MotionState.Grounded) return;
        Vx = 0;
        Vy = 0;
    }

    public void Freeze(bool frozen)
    {
        if (frozen)
        {
            State = MotionState.Frozen;
            _flight = null;
            return;
        }
        if (State != MotionState.Frozen) return;
        Vx = 0;
        Vy = 0;
        Wall = null;
        Thrown = false;
        _bounces = 0;
        _jumpFlight = false;
        State = IsSupported ? MotionState.Grounded : MotionState.Airborne;
    }

    public void BeginClimb(ClimbableWall wall)
    {
        if (Mode == MovementMode.FreeRoam) return; // no walls to climb on the whole desktop
        State = MotionState.Climbing;
        _flight = null;
        Wall = wall;
        Cx = wall.Side == WallSide.Left ? wall.X + BodyWidthPx / 2.0 : wall.X - BodyWidthPx / 2.0;
        Vx = 0;
        Vy = 0;
        Thrown = false;
        _climbVArt = 0;
        _bounces = 0;
        _jumpFlight = false;
    }

    public void SetClimbVelocity(double vyArt) => _climbVArt = double.IsFinite(vyArt) ? vyArt : 0;

    /// <summary>Vertical climb speed in art px/s (negative is up); 0 while clinging still or when not climbing.</summary>
    public double ClimbVelocityArt => _climbVArt;

    public void EndClimb(double outwardPushArt)
    {
        if (!double.IsFinite(outwardPushArt)) outwardPushArt = 0;
        var side = Wall?.Side ?? WallSide.Right;
        State = MotionState.Airborne;
        _flight = null;
        Vx = (side == WallSide.Right ? -outwardPushArt : outwardPushArt) * Scale;
        Vy = 0;
        Thrown = false;
        Wall = null;
        _climbVArt = 0;
        _bounces = 0;
        _jumpFlight = false;
    }

    public StepResult Step(double dtSeconds)
    {
        if (State is MotionState.Frozen or MotionState.Held || !(dtSeconds > 0))
            return new StepResult(SimEvents.None, 0, null, 0);

        var h = _t.SubStepSeconds;
        _acc += Math.Min(dtSeconds, _t.MaxDtSeconds);

        var ev = SimEvents.None;
        WallSide? wall = null;
        double impact = 0;
        var steps = 0;
        while (_acc >= h - 1e-9 && steps < _t.MaxSubsteps)
        {
            _acc = Math.Max(0, _acc - h);
            steps++;
            switch (State)
            {
                case MotionState.Grounded when Mode == MovementMode.FreeRoam: FreeGroundStep(h, ref ev, ref wall); break;
                case MotionState.Airborne when Mode == MovementMode.FreeRoam: FreeSlideStep(h, ref ev, ref wall); break;
                case MotionState.Climbing when Mode == MovementMode.FreeRoam: State = MotionState.Grounded; Wall = null; break;
                case MotionState.Grounded: GroundStep(h, ref ev, ref wall, ref impact); break;
                case MotionState.Airborne: AirStep(h, ref ev, ref wall, ref impact); break;
                case MotionState.Climbing: ClimbStep(h, ref ev); break;
                case MotionState.Flying: FlyStep(h, ref ev); break;
                default: _acc = 0; goto done;
            }
        }
        if (steps >= _t.MaxSubsteps) _acc = 0;
    done:
        return new StepResult(ev, steps, wall, impact);
    }

    private double FloorTol => _t.FloorTolArt * Scale;

    private bool BodyCovered(double cx, double feetY) => World.CoversBody(cx, feetY, BodyWidthPx, SizePx);

    /// <summary>Floor within tolerance of the feet, sampled at the centre and both body edges so a step-up
    /// (centre still over the lower neighbour) stays supported; null when nothing supports the pet.</summary>
    private double? SupportFloor()
    {
        var tol = FloorTol;
        var half = Math.Max(0, BodyWidthPx / 2.0 - 1);
        double? best = null;
        Probe(Cx);
        Probe(Cx + half);
        Probe(Cx - half);
        // D-08: window tops are probed at the centre only, so the pet falls once its centre leaves the segment.
        if (World.SurfaceFloorBelow(Cx, FeetY, tol) is { } sf && sf.Y - FeetY <= tol
            && (best is null || Math.Abs(sf.Y - FeetY) < Math.Abs(best.Value - FeetY)))
            best = sf.Y;
        return best;

        void Probe(double x)
        {
            var f = World.FloorBelow(x, FeetY, tol);
            if (f is not double v || v - FeetY > tol) return;
            if (best is null || Math.Abs(v - FeetY) < Math.Abs(best.Value - FeetY)) best = v;
        }
    }

    private void GroundStep(double h, ref SimEvents ev, ref WallSide? wall, ref double impact)
    {
        if (_walkArt != 0)
        {
            Vx = _walkArt * Scale;
        }
        else if (Vx != 0)
        {
            Vx *= Math.Exp(-_t.FrictionK * h);
            if (Math.Abs(Vx) < _t.FrictionStopArt * Scale) Vx = 0;
        }

        if (Vx != 0)
        {
            var cand = Cx + Vx * h;
            if (BodyCovered(cand, FeetY))
            {
                Cx = cand;
            }
            else
            {
                var dir = Math.Sign(Vx);
                var probe = cand + dir * BodyWidthPx / 2.0;
                var sf = World.StepUpFloor(probe, FeetY, _t.StepUpMaxArt * Scale, 0.5);
                if (sf is double s && BodyCovered(cand, s))
                {
                    Cx = cand;
                    FeetY = s;
                    ev |= SimEvents.SteppedUp;
                }
                else
                {
                    Cx = World.ClampBodyX(Cx, cand, FeetY, BodyWidthPx, SizePx);
                    impact = Math.Abs(Vx) / Scale;
                    Vx = 0;
                    ev |= SimEvents.HitWall;
                    wall = dir < 0 ? WallSide.Left : WallSide.Right;
                }
            }
        }

        if (SupportFloor() is double f)
        {
            FeetY = f;
        }
        else
        {
            State = MotionState.Airborne;
            Vy = 0;
            _bounces = 0;
            _jumpFlight = false;
            ev |= SimEvents.FellOff;
        }
    }

    private void AirStep(double h, ref SimEvents ev, ref WallSide? wall, ref double impact)
    {
        Vy += _t.GravityArt * Scale * h;
        var terminal = _t.TerminalVyArt * Scale;
        if (Vy > terminal) Vy = terminal;
        if (AirSpeedCapPx is double cap && cap > 0)
        {
            Vy = Math.Clamp(Vy, -cap, cap);
            Vx = Math.Clamp(Vx, -cap, cap);
        }

        if (Vx != 0)
        {
            var cand = Cx + Vx * h;
            if (BodyCovered(cand, FeetY))
            {
                Cx = cand;
            }
            else
            {
                var dir = Math.Sign(Vx);
                Cx = World.ClampBodyX(Cx, cand, FeetY, BodyWidthPx, SizePx);
                var side = dir < 0 ? WallSide.Left : WallSide.Right;
                var speedArt = Math.Abs(Vx) / Scale;
                wall = side;
                impact = speedArt;
                if (Thrown && speedArt >= _t.WallGrabMinSpeedArt && TryGrab(side) is ClimbableWall w)
                {
                    BeginClimb(w);
                    ev |= SimEvents.WallGrabbed;
                    return;
                }
                Vx = -Vx * _t.WallRestitution;
                ev |= SimEvents.HitWall;
            }
        }

        var prev = FeetY;
        var next = prev + Vy * h;
        if (Vy < 0)
        {
            if (BodyCovered(Cx, next))
            {
                FeetY = next;
            }
            else
            {
                FeetY = World.ClampBodyFeetY(Cx, prev, next, BodyWidthPx, SizePx);
                Vy = 0;
                ev |= SimEvents.HitCeiling;
            }
        }
        else if (Vy > 0)
        {
            var floor = World.FloorBelow(Cx, prev, FloorTol);
            if (World.SurfaceFloorBelow(Cx, prev, FloorTol) is { } surf && (floor is null || surf.Y < floor))
                floor = surf.Y;
            if (floor is double f && next >= f)
            {
                var vIn = Vy;
                FeetY = f;
                impact = vIn / Scale;
                var after = -vIn * (_jumpFlight ? 0 : _t.FloorRestitution);
                if (Math.Abs(after) < _t.LandingCancelArt * Scale || _bounces >= _t.MaxBounces)
                {
                    Vy = 0;
                    State = MotionState.Grounded;
                    Thrown = false;
                    _bounces = 0;
                    _jumpFlight = false;
                    ev |= SimEvents.Landed;
                }
                else
                {
                    Vy = after;
                    _bounces++;
                    ev |= SimEvents.Bounced;
                }
            }
            else
            {
                FeetY = next;
            }
        }

        // Safety net: never leave the union (T-03-15).
        if (State == MotionState.Airborne && !BodyCovered(Cx, FeetY) && World.FloorBelow(Cx, FeetY, FloorTol) is null
            && World.SurfaceFloorBelow(Cx, FeetY, FloorTol) is null)
        {
            var (nx, ny) = World.NearestValidPlacement(Cx, FeetY, BodyWidthPx, SizePx);
            Place(nx, ny);
        }
    }

    private ClimbableWall? TryGrab(WallSide side)
    {
        var w = World.FindClimbableWall(Cx, FeetY, BodyWidthPx, SizePx, 4);
        if (w is not ClimbableWall wall || wall.Side != side) return null;
        var floor = World.FloorBelow(Cx, FeetY, FloorTol);
        if (floor is not double f || f - FeetY < 0.5 * SizePx) return null;
        return wall;
    }

    private void ClimbStep(double h, ref SimEvents ev)
    {
        if (Wall is not ClimbableWall w) { State = MotionState.Airborne; return; }
        var next = FeetY + _climbVArt * Scale * h;
        var cap = w.FloorY - _t.ClimbCapFraction * (w.FloorY - w.TopY);
        var topBound = w.TopY + SizePx;
        var minFeet = Math.Max(cap, topBound);

        if (next >= w.FloorY)
        {
            FeetY = w.FloorY;
            State = MotionState.Grounded;
            Wall = null;
            _climbVArt = 0;
            Vx = 0;
            Vy = 0;
            ev |= SimEvents.ClimbFloorReached;
        }
        else if (next <= minFeet)
        {
            FeetY = minFeet;
            _climbVArt = 0;
            ev |= SimEvents.ClimbCapReached;
        }
        else
        {
            FeetY = next;
        }
    }
}
