namespace DesktopPet.Core.Toys;

/// <summary>Where the ball is: lying or rolling, in the user's hand, in flight after a throw, or in a pet's mouth.</summary>
public enum BallState { Resting, Held, Flying, Carried }

/// <summary>What one ball step did. <see cref="Squeak"/> is set for a bounce or landing hard enough to be heard.</summary>
public readonly record struct BallStep(bool Bounced, bool Landed, bool Squeak);

/// <summary>
/// Toys (0.3.0): the ball. It moves with the very same simulation as a pet (<see cref="PetSimulation"/>) in both movement modes,
/// with a bouncier tuning: on the taskbar and windows it falls, bounces on floors and window tops and rolls to a stop; on the whole
/// desktop it slides with friction and bounces off the work-area edges. Its world holds only the work area of the monitor it was
/// last released on (and the window tops inside it), so it can never leave that monitor. Pure: no Win32, no clock (times are
/// passed in), physical px.
/// </summary>
public sealed class ToyBall
{
    /// <summary>Ball diameter in art px (the pet is 64).</summary>
    public const double DiameterArt = 12;

    /// <summary>A bounce or landing at least this fast (art px/s) squeaks.</summary>
    public const double SqueakSpeedArt = 140;

    /// <summary>Untouched (by the user or a pet) this long while lying around, the ball disappears.</summary>
    public static readonly TimeSpan Expiry = TimeSpan.FromMinutes(5);

    /// <summary>Bouncier and rollier than a pet; never grabs a wall.</summary>
    public static PhysicsTuning Tuning { get; } = PhysicsTuning.Default with
    {
        FloorRestitution = 0.62,
        WallRestitution = 0.75,
        MaxBounces = 7,
        LandingCancelArt = 90,
        FrictionK = 1.4,
        FrictionStopArt = 10,
        StepUpMaxArt = 4,
        WallGrabMinSpeedArt = double.MaxValue,
        FreeSlideFrictionK = 1.3,
        FreeBounceRestitution = 0.75,
    };

    private readonly PetSimulation _sim;
    private double _angle;

    /// <summary>Creates a ball resting (or falling, if unsupported) at the feet point (cx, feetY) inside <paramref name="area"/>.</summary>
    public ToyBall(WorldGeometry world, PxRect area, double scale, MovementMode mode, double cx, double feetY, TimeSpan now)
    {
        if (!double.IsFinite(scale) || scale <= 0) scale = 1;
        var size = SizeFor(scale);
        Area = area;
        _sim = new PetSimulation(Tuning, Confine(world, area), scale, size, size);
        _sim.SetMode(mode);
        var (x, y) = _sim.World.NearestValidPlacement(cx, feetY, size, size);
        _sim.Place(x, y);
        State = _sim.State == MotionState.Grounded ? BallState.Resting : BallState.Flying;
        LastTouched = now;
    }

    /// <summary>Ball window size (px) at a scale: the diameter, at least 8 px.</summary>
    public static int SizeFor(double scale) => Math.Max(8, (int)Math.Round(DiameterArt * (double.IsFinite(scale) && scale > 0 ? scale : 1)));

    public BallState State { get; private set; }

    /// <summary>The work area of the ball's monitor: the only area it can be in.</summary>
    public PxRect Area { get; private set; }

    public double Cx => _sim.Cx;
    public double FeetY => _sim.FeetY;
    public double CenterY => _sim.FeetY - _sim.SizePx / 2.0;
    public int SizePx => _sim.SizePx;
    public double Radius => _sim.SizePx / 2.0;
    public double Scale => _sim.Scale;
    public MovementMode Mode => _sim.Mode;
    public PxPoint TopLeft => _sim.TopLeft;
    public double Vx => _sim.Vx;
    public double Vy => _sim.Vy;

    /// <summary>On the floor (lying or rolling): a pet can pick it up.</summary>
    public bool Grounded => State is BallState.Resting or BallState.Flying && _sim.State == MotionState.Grounded;

    /// <summary>Rolling angle in radians (for the drawn stripe); grows with the distance rolled.</summary>
    public double Angle => _angle;

    /// <summary>The last time the user or a pet touched the ball.</summary>
    public TimeSpan LastTouched { get; private set; }

    /// <summary>True when it lay untouched for <see cref="Expiry"/>. Never while held or carried.</summary>
    public bool IsExpired(TimeSpan now) => State is BallState.Resting or BallState.Flying && now - LastTouched >= Expiry;

    public void Touch(TimeSpan now) => LastTouched = now;

    /// <summary>The user grabbed it.</summary>
    public void Hold(TimeSpan now)
    {
        _sim.BeginHold();
        State = BallState.Held;
        LastTouched = now;
    }

    /// <summary>Moves a held or carried ball so its centre is at (cx, centerY). Not confined while in a hand or a mouth.</summary>
    public void MoveTo(double cx, double centerY)
    {
        if (State is not (BallState.Held or BallState.Carried)) return;
        var prev = _sim.Cx;
        _sim.SetHeldFeet(cx, centerY + _sim.SizePx / 2.0);
        if (double.IsFinite(prev)) Roll(_sim.Cx - prev);
    }

    /// <summary>
    /// Lets go of a held or carried ball with a velocity in art px/s. Its monitor becomes the one whose work area
    /// (<paramref name="area"/>) it is released in, and from now on it stays inside it.
    /// </summary>
    public void Release(WorldGeometry world, PxRect area, double vxArt, double vyArt, TimeSpan now)
    {
        if (State is not (BallState.Held or BallState.Carried)) return;
        Area = area;
        _sim.SetWorld(Confine(world, area));
        var (x, y) = _sim.World.CoversBody(_sim.Cx, _sim.FeetY, _sim.SizePx, _sim.SizePx)
            ? (_sim.Cx, _sim.FeetY)
            : _sim.World.NearestValidPlacement(_sim.Cx, _sim.FeetY, _sim.SizePx, _sim.SizePx);
        if (_sim.Mode == MovementMode.FreeRoam) (x, y) = _sim.ClampFree(x, y);
        _sim.Place(x, y);
        _sim.Release(vxArt, vyArt, thrown: false); // never thrown: a ball does not grab walls
        State = BallState.Flying;
        LastTouched = now;
    }

    /// <summary>A pet picked it up: it now follows the pet's mouth (<see cref="MoveTo"/>) until <see cref="Release"/>.</summary>
    public void Carry(TimeSpan now)
    {
        _sim.BeginHold();
        State = BallState.Carried;
        LastTouched = now;
    }

    /// <summary>The world changed (windows moved, monitors changed): keep only this ball's monitor.</summary>
    public void SetWorld(WorldGeometry world, PxRect area)
    {
        var sameArea = area == Area;
        Area = area;
        _sim.SetWorld(Confine(world, area));
        // A ball in the air, or rolling on something that is still there, keeps its speed (ADR 0025): the window list is
        // re-read often, and the next step already collides with the new world.
        if (sameArea && (_sim.State == MotionState.Airborne || (_sim.State == MotionState.Grounded && _sim.IsSupported))) return;
        if (State is BallState.Resting && !_sim.IsSupported) State = BallState.Flying;
        if (State is BallState.Resting or BallState.Flying)
        {
            _sim.Freeze(true); // re-resolve the support (Freeze(false) lands or falls)
            _sim.Freeze(false);
            if (!_sim.World.CoversBody(_sim.Cx, _sim.FeetY, _sim.SizePx, _sim.SizePx))
            {
                var (x, y) = _sim.World.NearestValidPlacement(_sim.Cx, _sim.FeetY, _sim.SizePx, _sim.SizePx);
                _sim.Place(x, y);
            }
            if (_sim.State != MotionState.Grounded) State = BallState.Flying;
        }
    }

    /// <summary>The movement mode changed: a lying ball on the taskbar falls to the floor; on the whole desktop it stays put.</summary>
    public void SetMode(MovementMode mode)
    {
        if (mode == _sim.Mode) return;
        _sim.SetMode(mode);
        if (State is BallState.Held or BallState.Carried) return;
        _sim.Place(_sim.Cx, _sim.FeetY);
        State = _sim.State == MotionState.Grounded ? BallState.Resting : BallState.Flying;
    }

    /// <summary>New monitor scale: the ball keeps its feet point and changes its size.</summary>
    public void SetScale(double scale)
    {
        if (!double.IsFinite(scale) || scale <= 0 || Math.Abs(scale - _sim.Scale) < 1e-9) return;
        var size = SizeFor(scale);
        _sim.SetScale(scale, size, size);
    }

    /// <summary>Advances a free ball. Held and carried balls do not move on their own.</summary>
    public BallStep Step(double dtSeconds)
    {
        if (State is BallState.Held or BallState.Carried || !(dtSeconds > 0) || !double.IsFinite(dtSeconds)) return default;
        if (State == BallState.Resting && _sim.State == MotionState.Grounded && _sim.Vx == 0 && _sim.Vy == 0) return default;
        var speedBefore = Math.Sqrt(_sim.Vx * _sim.Vx + _sim.Vy * _sim.Vy) / _sim.Scale;
        var prev = _sim.Cx;
        var r = _sim.Step(dtSeconds);
        Roll(_sim.Cx - prev);
        var bounced = (r.Events & (SimEvents.Bounced | SimEvents.HitWall)) != 0;
        var landed = (r.Events & SimEvents.Landed) != 0;
        var hit = Math.Max(r.ImpactSpeedArt, bounced ? speedBefore : 0);
        if (_sim.State == MotionState.Grounded && _sim.Vx == 0 && _sim.Vy == 0) State = BallState.Resting;
        else State = BallState.Flying;
        return new BallStep(bounced, landed, (bounced || landed) && hit >= SqueakSpeedArt);
    }

    /// <summary>True while the ball still moves on its own (in flight, bouncing or rolling).</summary>
    public bool Moving => State == BallState.Flying;

    private void Roll(double dx)
    {
        if (!double.IsFinite(dx) || Radius <= 0) return;
        _angle = (_angle + dx / Radius) % (2 * Math.PI);
    }

    /// <summary>
    /// The ball's world: only <paramref name="area"/>, plus the window tops that lie inside it (clipped to it), so it bounces off
    /// that monitor's edges and never reaches another one.
    /// </summary>
    public static WorldGeometry Confine(WorldGeometry world, PxRect area)
    {
        var tops = new List<SurfaceSegment>();
        foreach (var s in world.Surfaces)
        {
            if (s.Y <= area.Top || s.Y > area.Bottom) continue;
            var x0 = Math.Max(s.X0, area.Left);
            var x1 = Math.Min(s.X1, area.Right);
            if (x1 - x0 < 2) continue;
            tops.Add(s with { X0 = x0, X1 = x1 });
        }
        return WorldGeometry.FromWorkAreas(new[] { area }).WithSurfaces(tops);
    }
}
