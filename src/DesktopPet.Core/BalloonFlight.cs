namespace DesktopPet.Core;

/// <summary>ADR 0015: where the balloon house is in its cycle.</summary>
public enum BalloonPhase
{
    /// <summary>The setting is off: a plain house.</summary>
    Off,
    /// <summary>Rising off the ground on a full bunch.</summary>
    Lifting,
    /// <summary>In the air: a glide to a new spot, then a rest with nothing drawn.</summary>
    Floating,
    /// <summary>The pop frame, shown briefly where the balloons burst.</summary>
    Popped,
    /// <summary>Falling with gravity to the surface below.</summary>
    Falling,
    /// <summary>On the ground while balloons regrow; with a full bunch it waits until it may lift again.</summary>
    Regrowing,
}

/// <summary>What one <see cref="BalloonFlight.Step"/> asks of the host.</summary>
[Flags]
public enum BalloonEvents
{
    None = 0,
    /// <summary>Draw a frame now.</summary>
    Redraw = 1,
    /// <summary>A drift started: the ground spot moves under its target (<see cref="BalloonFlight.TargetCx"/>).</summary>
    MovedSpot = 2,
    /// <summary>The fall ended on the ground spot.</summary>
    Landed = 4,
    /// <summary>One balloon regrew.</summary>
    Grew = 8,
    /// <summary>The balloons burst (a pet came close or went in).</summary>
    Popped = 16,
}

/// <summary>What the host tells the flight each step. Ground* is the house's resting spot (for a floating house: the
/// surface below it, which is where pets walk to).</summary>
public readonly record struct BalloonContext(PxRect Work, int Size, double GroundCx, double GroundFeetY, bool Occupied,
    IReadOnlyList<BalloonPet> Pets);

/// <summary>
/// ADR 0015: the balloon house cycle, Floating -> Popped -> Falling -> Regrowing -> Lifting -> Floating. Pure state on a
/// caller-supplied clock (no timers): frames are needed only while it glides, pops, falls or lifts
/// (<see cref="NeedsFrames"/>); a rest or a grounded regrow draws once per change and nothing in between.
/// </summary>
public sealed class BalloonFlight
{
    public const int Bunch = 5;
    public static readonly TimeSpan PopShow = TimeSpan.FromMilliseconds(250);

    /// <summary>Gravity in house sizes per second squared (about 0.8 s to fall a 1080 p monitor at 100 %).</summary>
    public const double GravitySizes = 20;

    private readonly BalloonDriftPlanner _planner;
    private BalloonLift _lift = new();
    private double _liftFrom, _liftTo;
    private bool _gliding;
    private double _fromCx, _fromFeet, _toCx, _toFeet;
    private TimeSpan _glideStart, _glideLength;
    private TimeSpan _restUntil, _nextAt, _phaseStart;
    private double _fallFrom;

    public BalloonFlight(BalloonDriftPlanner planner) => _planner = planner;

    public BalloonPhase Phase { get; private set; } = BalloonPhase.Off;

    /// <summary>Balloons on the house: 5 while it flies, 0 to 5 on the ground.</summary>
    public int Balloons { get; private set; }

    /// <summary>Where the house is drawn: centre and bottom edge.</summary>
    public double Cx { get; private set; }
    public double FeetY { get; private set; }

    /// <summary>The house centre at the end of the current glide (or where it rests).</summary>
    public double TargetCx => _gliding ? _toCx : Cx;
    public double TargetFeetY => _gliding ? _toFeet : FeetY;

    public bool Airborne => Phase is BalloonPhase.Lifting or BalloonPhase.Floating or BalloonPhase.Popped or BalloonPhase.Falling;

    public bool IsGliding => Phase == BalloonPhase.Floating && _gliding;

    /// <summary>True only while something moves: a glide, the pop frame, a fall or a lift-off. Never during a rest.</summary>
    public bool NeedsFrames => IsGliding || Phase is BalloonPhase.Lifting or BalloonPhase.Popped or BalloonPhase.Falling;

    /// <summary>The setting turned on: the house starts on the ground with a full bunch and lifts at the next step.</summary>
    public void Enable(double groundCx, double groundFeetY, TimeSpan now)
    {
        if (Phase != BalloonPhase.Off) return;
        Phase = BalloonPhase.Regrowing;
        Balloons = Bunch;
        Cx = groundCx;
        FeetY = groundFeetY;
        _gliding = false;
        _nextAt = now;
    }

    /// <summary>The setting turned off: a plain house again (the host lands it; nothing pops).</summary>
    public void Disable()
    {
        Phase = BalloonPhase.Off;
        _gliding = false;
    }

    /// <summary>A pet came close (or entered): a flying house pops. True when it popped now.</summary>
    public bool Pop(TimeSpan now)
    {
        if (Phase is not (BalloonPhase.Floating or BalloonPhase.Lifting)) return false;
        Phase = BalloonPhase.Popped;
        Balloons = 0;
        _gliding = false;
        _phaseStart = now;
        return true;
    }

    /// <summary>A pet went in: the house is on the ground at once, whatever it was doing (never drawn flying with a pet
    /// inside). True when the balloons popped now.</summary>
    public bool PopAndLand(double groundCx, double groundFeetY, TimeSpan now)
    {
        if (!Airborne) return false;
        var popped = Pop(now);
        LandAt(groundCx, groundFeetY, now);
        return popped;
    }

    /// <summary>Hidden mid-motion: finish the motion at once (a glide ends at its target, a fall lands).</summary>
    public void Settle(double groundCx, double groundFeetY, TimeSpan now)
    {
        switch (Phase)
        {
            case BalloonPhase.Floating when _gliding:
                Cx = _toCx;
                FeetY = _toFeet;
                _gliding = false;
                _restUntil = now + _planner.NextRest();
                break;
            case BalloonPhase.Lifting:
                FeetY = _liftTo;
                Phase = BalloonPhase.Floating;
                _restUntil = now + _planner.NextRest();
                break;
            case BalloonPhase.Popped or BalloonPhase.Falling:
                LandAt(groundCx, groundFeetY, now);
                break;
        }
    }

    /// <summary>The user dropped the house: it rests where it landed and keeps its balloons (a full bunch lifts again
    /// after a rest). Balloons already popped regrow as before.</summary>
    public void Dropped(double groundCx, double groundFeetY, TimeSpan now)
    {
        if (Phase == BalloonPhase.Off) return;
        var full = Phase is BalloonPhase.Floating or BalloonPhase.Lifting || (Phase == BalloonPhase.Regrowing && Balloons == Bunch);
        if (Phase is BalloonPhase.Popped or BalloonPhase.Falling) Balloons = 0;
        Phase = BalloonPhase.Regrowing;
        _gliding = false;
        Cx = groundCx;
        FeetY = groundFeetY;
        if (full) { Balloons = Bunch; _nextAt = now + _planner.NextRest(); }
        else if (_nextAt <= now) _nextAt = now + _planner.NextRegrow();
    }

    private void LandAt(double groundCx, double groundFeetY, TimeSpan now)
    {
        Phase = BalloonPhase.Regrowing;
        Balloons = 0;
        _gliding = false;
        Cx = groundCx;
        FeetY = groundFeetY;
        _nextAt = now + _planner.NextRegrow();
    }

    public BalloonEvents Step(TimeSpan now, in BalloonContext c)
    {
        if (c.Occupied && Airborne) // a pet went in: never drawn flying with a pet inside
        {
            var popped = PopAndLand(c.GroundCx, c.GroundFeetY, now);
            return BalloonEvents.Landed | BalloonEvents.Redraw | (popped ? BalloonEvents.Popped : BalloonEvents.None);
        }
        if (Phase is BalloonPhase.Floating or BalloonPhase.Lifting && BalloonProximity.AnyClose(c.Pets, Cx, FeetY, c.Size))
        {
            Pop(now);
            return BalloonEvents.Popped | BalloonEvents.Redraw;
        }
        switch (Phase)
        {
            case BalloonPhase.Regrowing:
                return StepGround(now, c);
            case BalloonPhase.Lifting:
            {
                FeetY = _liftFrom + (_liftTo - _liftFrom) * _lift.At(now);
                if (_lift.IsMoving(now)) return BalloonEvents.Redraw;
                FeetY = _liftTo;
                Phase = BalloonPhase.Floating;
                _restUntil = now + _planner.NextRest();
                return BalloonEvents.Redraw;
            }
            case BalloonPhase.Floating:
                return StepFloat(now, c);
            case BalloonPhase.Popped:
                if (now - _phaseStart < PopShow) return BalloonEvents.None;
                Phase = BalloonPhase.Falling;
                _phaseStart = now;
                _fallFrom = FeetY;
                return BalloonEvents.Redraw;
            case BalloonPhase.Falling:
            {
                var t = (now - _phaseStart).TotalSeconds;
                var y = _fallFrom + 0.5 * GravitySizes * Math.Max(1, c.Size) * t * t;
                if (y < c.GroundFeetY)
                {
                    FeetY = y;
                    return BalloonEvents.Redraw;
                }
                LandAt(c.GroundCx, c.GroundFeetY, now);
                return BalloonEvents.Landed | BalloonEvents.Redraw;
            }
            default:
                return BalloonEvents.None;
        }
    }

    private BalloonEvents StepGround(TimeSpan now, in BalloonContext c)
    {
        var moved = Cx != c.GroundCx || FeetY != c.GroundFeetY;
        Cx = c.GroundCx;
        FeetY = c.GroundFeetY;
        if (Balloons < Bunch)
        {
            if (now < _nextAt) return BalloonEvents.None;
            Balloons++;
            _nextAt = Balloons == Bunch ? now : now + _planner.NextRegrow();
            return BalloonEvents.Grew | BalloonEvents.Redraw;
        }
        if (c.Occupied || now < _nextAt) return BalloonEvents.None; // a sleeping pet keeps it on the ground
        var rise = BalloonLift.Altitude(1, c.Size, FeetY, c.Work.Top);
        if (rise < 1 || BalloonProximity.AnyClose(c.Pets, Cx, FeetY - rise, c.Size))
        {
            _nextAt = now + _planner.NextRest(); // no room, or a pet right here would pop it at once: try later
            return moved ? BalloonEvents.Redraw : BalloonEvents.None;
        }
        Phase = BalloonPhase.Lifting;
        _lift = new BalloonLift();
        _lift.SetUp(true, now);
        _liftFrom = FeetY;
        _liftTo = FeetY - rise;
        return BalloonEvents.Redraw;
    }

    private BalloonEvents StepFloat(TimeSpan now, in BalloonContext c)
    {
        if (_gliding)
        {
            var t = Math.Clamp((now - _glideStart) / _glideLength, 0, 1);
            var e = t * t * (3 - 2 * t);
            Cx = _fromCx + (_toCx - _fromCx) * e;
            FeetY = _fromFeet + (_toFeet - _fromFeet) * e;
            if (t < 1) return BalloonEvents.Redraw;
            _gliding = false;
            _restUntil = now + _planner.NextRest();
            return BalloonEvents.Redraw;
        }

        // A scale or monitor change may leave it outside the work area: back inside at once.
        var (kx, ky) = BalloonDriftPlanner.Clamp(Cx, FeetY, c.Work, c.Size);
        var events = BalloonEvents.None;
        if (kx != Cx || ky != FeetY)
        {
            Cx = kx;
            FeetY = ky;
            events = BalloonEvents.Redraw | BalloonEvents.MovedSpot;
        }
        if (now < _restUntil) return events;

        var (nx, ny) = _planner.NextSpot(Cx, FeetY, c.Work, c.Size, c.Pets);
        var dist = Math.Sqrt((nx - Cx) * (nx - Cx) + (ny - FeetY) * (ny - FeetY));
        if (dist < 1)
        {
            _restUntil = now + _planner.NextRest();
            return events;
        }
        _fromCx = Cx;
        _fromFeet = FeetY;
        _toCx = nx;
        _toFeet = ny;
        _glideStart = now;
        _glideLength = BalloonDriftPlanner.GlideFor(dist, c.Size);
        _gliding = true;
        return events | BalloonEvents.MovedSpot | BalloonEvents.Redraw;
    }
}
