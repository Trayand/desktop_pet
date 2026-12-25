using DesktopPet.Core.Packs;
using DesktopPet.Core.Expression;

namespace DesktopPet.Core;

public enum PetActivity { None, Napping, Eating, SleepingInHouse }

/// <summary>One-shot notification for the controller, read once through <see cref="PetAgent.TakeEvent"/>.</summary>
public enum AgentEvent { None, EatCompleted, SleepEntered, Woke, PlayArrived }

/// <summary>Cursor X (physical px) supplied by the controller; ChaseAllowed is false off-monitor, in cooldown or while napping.
/// Y and Above (cursor above the pet, climbing chase) are held only as the same per-poll agent state as X: replaced or
/// cleared at every SetCursor, never logged or stored elsewhere (D-13).</summary>
public readonly record struct CursorTarget(double X, bool ChaseAllowed, double? Y = null, bool Above = false);

public enum AgentPhase { Falling, Resting, Walking, Running, Jumping, ClimbApproach, Clinging, Stunned, Held, Frozen, Crouching, FlyUp, GlideDown, WindowClimb }

/// <summary>Anim is a logical name for AnimationChains.For: idle walk run sit sleep jump climb cling fall held.</summary>
public readonly record struct AgentView(string Anim, bool FacingLeft, TimeSpan AnimStart, bool Moving);

/// <summary>
/// Behaviour state machine over <see cref="PetSimulation"/> (D-01..D-05, D-18, D-19, D-22, D-26, D-27, D-34).
/// Pure Core: no clocks, the caller supplies dt. Plans come from <see cref="BehaviorSelector"/>.
/// </summary>
public sealed partial class PetAgent
{
    /// <summary>D-08: pre-jump anticipation for the wander jump only; the jump impulse is applied when it ends.</summary>
    public const double PreJumpSeconds = 0.12;

    public const double StunSeconds = 0.5, NoSleepAfterLandingSeconds = 5.0, ClimbSpeedArt = 60.0, DetachPushArt = 60.0;

    private const double RoomLimitArt = 600, ClimbReachArt = 400, WallContactPx = 1.0;

    /// <summary>Phase 15 (D-05): climb segment 6 s, hold at the cursor height 1 s, approach 8 s (CursorFollow.ChaseMaxSeconds), total 14 s.</summary>
    public const double ChaseClimbMaxSeconds = 6.0, ChaseHoldSeconds = 1.0, ChaseTotalMaxSeconds = 14.0;

    /// <summary>A rect whose top is within this many px of the feet does not cover the wall column (auto-hidden taskbar sliver).</summary>
    private const double CoverTopTolPx = 2.0;

    private enum RouteKind { None, Hop, Wall }

    // Phase 15 chase route (hop onto a window top, or climb a wall) toward a cursor above the pet.
    private RouteKind _route;
    private double _routeApproachEnd;
    private double _routeY;
    private bool _routeAtTarget;
    private PxRect[] _occluders = new PxRect[16];
    private int _occluderCount;

    private readonly PetSimulation _sim;
    private readonly BehaviorSelector _selector;
    private readonly Random _rng;

    private double _now;
    private double _noSleepUntil;
    private double _restEnd;
    private double _stunEnd;
    private double _clingEnd;
    private double _climbFlipAt;
    private double _clingDuration;
    private double _target;
    private int _walkDir;
    private int _climbDir;
    private WallSide _approachSide;
    private Behavior? _previous;
    private bool _frozen;
    private bool _save;
    private bool _reachPending;
    private int _reachDir;
    private double _crouchEnd;
    private int _crouchDir;

    // Phase 5 reactions (D-05, D-06, D-09). Inputs are set by the controller; all behaviour stays here.
    public const double NapStretchSeconds = 1.5;
    private NeedsBias? _bias;
    private double _durationScale = 1.0;
    private int _lookDirection;
    private CursorTarget? _cursor;
    private bool _chase;
    private double _chaseEnd;
    private bool _runAway;
    private double _runAwayEnd;
    private int _pendingRunDir;
    private double _pendingRunSeconds;

    // Phase 5 eat and go-home (D-12, D-13, D-17).
    public const double EatStandOffArt = 18, HomeStandOffArt = 6, WakeStunSeconds = 0.5, WakeSurprisedStunSeconds = 1.5;
    private const double SameFloorTolScale = 4;
    private PropTarget? _food;
    private PropTarget? _home;
    private bool _eatPending;
    private bool _homePending;

    // Owner feedback: food is always answered. Opt-in so the plain agent keeps its weighted-selection behaviour.
    public const double HappyAfterEatSeconds = 8.0, FoodRushSeconds = 6.0;
    private const double ApproachRetrySeconds = 3.0;
    private BehaviorPlan? _forced;
    private bool _rushing;
    private bool _forcedRun;
    private double _rushRetryAt;

    /// <summary>When true the pet runs to offered food at once, whatever its hunger, and is happy for a while afterwards.</summary>
    public bool AnswersFood { get; set; }

    // Owner feedback: a requested house visit (a click on the house, or a spontaneous nap). 0 seconds = no request.
    public const double HomeRequestSeconds = 30;
    private double _homeNapSeconds;
    private bool _homeRun;
    private double _homeRequestEnds;
    private double _homeSeconds;

    /// <summary>True while the pet has a request to go to the house or is walking there.</summary>
    public bool HeadingHome => _homeNapSeconds > 0 || _homePending;

    /// <summary>Length of the nap the pet just entered the house for; null for a tired sleep (energy decides the wake).</summary>
    public TimeSpan? HouseNapLength => _homeSeconds > 0 ? TimeSpan.FromSeconds(_homeSeconds) : null;

    /// <summary>Owner feedback: when true, about half of ordinary sleep choices wish for a house nap (see <see cref="TakeHouseNapWish"/>).</summary>
    public bool HouseNapsEnabled { get; set; }

    public const double HouseNapChance = 0.5, HouseNapMinSeconds = 30, HouseNapMaxSeconds = 90;
    private const double RequestPollSeconds = 0.25;
    private TimeSpan? _napWish;

    /// <summary>Returns and clears the nap length wished for by the last ordinary sleep choice (null = none).</summary>
    public TimeSpan? TakeHouseNapWish()
    {
        var w = _napWish;
        _napWish = null;
        return w;
    }

    /// <summary>True when the pet could walk (or hop) to <paramref name="target"/> from where it stands now.</summary>
    public bool CanReachProp(PropTarget? target)
    {
        var saved = _home;
        _home = Finite(target);
        try { return BuildContext().Home.Available; }
        finally { _home = saved; }
    }

    // Owner feedback: a hungry pet with an empty bowl goes and sits by the bowl.
    public const double BowlSitSeconds = 30, BowlFreeSeconds = 20;
    private PropTarget? _bowlSpot;
    private bool _bowlWaitPending;
    private double _bowlWaitRetryAt;

    /// <summary>The bowl to wait by while hungry and the bowl is empty; null when not hungry (or no bowl is shown).</summary>
    public void SetBowlSpot(PropTarget? spot) => _bowlSpot = Finite(spot);

    /// <summary>True while the pet sits by the empty bowl waiting for food.</summary>
    public bool WaitingByBowl { get; private set; }

    private void TryWaitByBowl()
    {
        if (!CanInterrupt() || _now < _bowlWaitRetryAt) return;
        var hint = PropHint(_bowlSpot, EatStandOffArt, null);
        if (!hint.Available) return;
        _sim.SetWalkIntent(0);
        _previous = Behavior.Sit;
        if (hint.DistanceArt * _sim.Scale < 1) { SitByBowl(); return; }
        _walkDir = hint.Direction < 0 ? -1 : 1;
        _facingLeft = _walkDir < 0;
        _target = _sim.Cx + _walkDir * hint.DistanceArt * _sim.Scale;
        _bowlWaitPending = true;
        _sim.SetWalkIntent(_walkDir * BehaviorSelector.WalkSpeedArt);
        if (FreeRoaming) GoToProp(_bowlSpot, EatStandOffArt, BehaviorSelector.WalkSpeedArt);
        Phase = AgentPhase.Walking;
        SetAnim("walk");
    }

    private void TickApproachBowl(StepResult r)
    {
        var reached = Reached();
        if (_bowlSpot is null || _food is not null || (r.Events & SimEvents.HitWall) != 0)
        {
            _bowlWaitPending = false;
            _sim.SetWalkIntent(0);
            _bowlWaitRetryAt = _now + BowlFreeSeconds;
            StartNext();
            return;
        }
        if (reached) SitByBowl();
    }

    private void SitByBowl()
    {
        _bowlWaitPending = false;
        _sim.SetWalkIntent(0);
        _save = true;
        // Face the bowl while waiting.
        if (_bowlSpot is { } b && Math.Abs(b.Cx - _sim.Cx) >= 1) _facingLeft = b.Cx < _sim.Cx;
        WaitingByBowl = true;
        _bowlWaitRetryAt = _now + BowlSitSeconds + BowlFreeSeconds;
        EnterRest("sit", BowlSitSeconds);
    }

    /// <summary>Asks the pet to go into the house for <paramref name="nap"/>. It starts as soon as it can, within <see cref="HomeRequestSeconds"/>.</summary>
    public void RequestHome(TimeSpan nap, bool run)
    {
        if (!(nap > TimeSpan.Zero) || Activity == PetActivity.SleepingInHouse) return;
        _homeNapSeconds = nap.TotalSeconds;
        _homeRun = run;
        _homeRequestEnds = _now + HomeRequestSeconds;
    }

    // Phase 7 icon play (D-11, D-17): a separate target, never a world surface.
    public const double PlayStandOffArt = 0, PlayRestSeconds = 20;
    private PropTarget? _play;
    private bool _playPending;
    private double _eatSeconds;
    private AgentEvent _event;

    private string _anim = "idle";
    private TimeSpan _animStart;
    private bool _facingLeft;

    private readonly bool _restOnly;

    /// <param name="restOnly">Diagnostics hook for the idle CPU gate (D-11): only idle, sit and sleep are ever chosen.</param>
    public PetAgent(PetSimulation sim, BehaviorSelector selector, Random rng, bool restOnly = false)
    {
        _restOnly = restOnly;
        _sim = sim;
        _selector = selector;
        _rng = rng;
        Phase = AgentPhase.Falling;
        SyncToSim();
    }

    public AgentPhase Phase { get; private set; }

    /// <summary>D-15: Phase 9 expressive behaviour (wander-jump anticipation). Default false = exact Phase 8 behaviour.</summary>
    public bool ExpressiveEnabled { get; set; }

    /// <summary>Test-only seam: replaces the selector while set (default null = real selection).</summary>
    internal Func<SelectionContext, BehaviorPlan>? PlanOverride { get; set; }

    internal bool ReachPending => _reachPending;

    /// <summary>Events of the most recent simulation step (None while held or frozen).</summary>
    public SimEvents LastEvents { get; private set; }

    /// <summary>D-12: impact speed (art px/s) of the most recent step, 0 on ticks without an impact (and while held or frozen).</summary>
    public double LastImpactSpeedArt { get; private set; }

    public TimeSpan Now => TimeSpan.FromSeconds(_now);

    public AgentView View => new(_anim, _facingLeft, _animStart, IsMoving);

    private bool IsMoving => Phase is AgentPhase.Falling or AgentPhase.Walking or AgentPhase.Running
        or AgentPhase.Jumping or AgentPhase.ClimbApproach or AgentPhase.Clinging
        or AgentPhase.FlyUp or AgentPhase.GlideDown or AgentPhase.WindowClimb;

    public PetActivity Activity { get; private set; }

    /// <summary>True while a cursor chase is running, including a Phase 15 wall or hop route (the controller starts the chase cooldown from this).</summary>
    public bool IsChasing => _chase || _route != RouteKind.None;

    /// <summary>True only while the wall-climb route runs; the controller passes it as CursorInputs.ClimbChasing.</summary>
    public bool IsClimbChase => _route == RouteKind.Wall;

    /// <summary>
    /// D-03: rects of visible windows (occluders), copied and validated, replaced wholesale on every call and not cleared by Reset
    /// (world state like SetWorld). Rects only: no ids, titles or process names.
    /// </summary>
    public void SetOccluders(IReadOnlyList<PxRect> rects)
    {
        _occluderCount = 0;
        if (rects is null) return;
        var n = Math.Min(rects.Count, SurfaceGeometry.MaxWindows);
        if (_occluders.Length < n) _occluders = new PxRect[n];
        for (var i = 0; i < n; i++)
        {
            var r = rects[i];
            if (r.Right <= r.Left || r.Bottom <= r.Top) continue;
            if (Math.Abs((long)r.Left) > 100000 || Math.Abs((long)r.Top) > 100000
                || Math.Abs((long)r.Right) > 100000 || Math.Abs((long)r.Bottom) > 100000) continue;
            _occluders[_occluderCount++] = r;
        }
    }

    /// <summary>D-03: any stored window rect over the body-wide column beside the wall, above the feet. Never reads Surfaces.</summary>
    private bool WallColumnCovered(ClimbableWall wall)
    {
        double lo = wall.Side == WallSide.Left ? wall.X : wall.X - _sim.BodyWidthPx;
        double hi = lo + _sim.BodyWidthPx;
        var feet = _sim.FeetY - CoverTopTolPx;
        for (var i = 0; i < _occluderCount; i++)
        {
            var r = _occluders[i];
            if (r.Left < hi && r.Right > lo && r.Top < feet && r.Bottom > wall.TopY) return true;
        }
        return false;
    }

    /// <summary>Null while napping (D-05): UntilBehaviourEnd returns null for Activity Napping, never a TimeSpan from infinity.</summary>
    public TimeSpan? UntilBehaviourEnd
    {
        get
        {
            if (Activity is PetActivity.Napping or PetActivity.SleepingInHouse) return null;
            TimeSpan? end = Phase switch
            {
                AgentPhase.Resting => TimeSpan.FromSeconds(Math.Max(0, _restEnd - _now)),
                AgentPhase.Stunned => TimeSpan.FromSeconds(Math.Max(0, _stunEnd - _now)),
                AgentPhase.Crouching => TimeSpan.FromSeconds(Math.Max(0, _crouchEnd - _now)),
                _ => null,
            };
            // A pending house request is re-checked a few times a second while resting, so it starts promptly.
            if (_homeNapSeconds > 0 && end is { } e && e.TotalSeconds > RequestPollSeconds) end = TimeSpan.FromSeconds(RequestPollSeconds);
            // A peek visit: its glance changes are behaviour deadlines too; an open request is re-checked like a house request.
            if (VisitPoseChangeAt() is { } pose && end is { } e2 && pose - _now < e2.TotalSeconds) end = TimeSpan.FromSeconds(Math.Max(0, pose - _now));
            if (_visitSpot is not null && end is { } e3 && e3.TotalSeconds > RequestPollSeconds) end = TimeSpan.FromSeconds(RequestPollSeconds);
            return end;
        }
    }

    /// <summary>D-34: never reported while airborne, clinging or held.</summary>
    public bool SaveRequested => _save
        && Phase is not (AgentPhase.Falling or AgentPhase.Jumping or AgentPhase.Clinging or AgentPhase.Held or AgentPhase.Crouching
            or AgentPhase.FlyUp or AgentPhase.GlideDown or AgentPhase.WindowClimb);

    public void AcknowledgeSave() => _save = false;

    internal SelectionContext BuildContext()
    {
        if (FreeRoaming) return BuildFreeContext();
        var scale = _sim.Scale;
        var w = _sim.World;
        var left = w.FreeRun(_sim.Cx, _sim.FeetY, _sim.BodyWidthPx, _sim.SizePx, -1, RoomLimitArt * scale) / scale;
        var right = w.FreeRun(_sim.Cx, _sim.FeetY, _sim.BodyWidthPx, _sim.SizePx, 1, RoomLimitArt * scale) / scale;
        var dir = 0;
        var dist = 0.0;
        ClimbableWall? foundWall = null;
        // D-08: a window edge is not a wall; never offer a climb while standing on a window top.
        if (_sim.SupportSurfaceId is null
            && w.FindClimbableWall(_sim.Cx, _sim.FeetY, _sim.BodyWidthPx, _sim.SizePx, ClimbReachArt * scale) is ClimbableWall wall)
        {
            dir = wall.Side == WallSide.Left ? -1 : 1;
            dist = Math.Max(0, WallGap(wall)) / scale;
            foundWall = wall;
        }
        var reachDir = 0;
        var reachApproach = 0.0;
        ReachTarget? reachTarget = null;
        // D-15: only from a settled ground state, never while climbing, held, frozen or in rest-only diagnostics.
        if (_sim.State == MotionState.Grounded && !_frozen && !_restOnly
            && Phase is not (AgentPhase.ClimbApproach or AgentPhase.Clinging or AgentPhase.Held or AgentPhase.Frozen or AgentPhase.Crouching)
            && ReachPlanner.Pick(w.Surfaces, _sim.Cx, _sim.FeetY, _sim.SupportSurfaceId, _sim.BodyWidthPx, scale, _sim) is ReachTarget t)
        {
            reachDir = t.Direction;
            reachApproach = t.ApproachPx / scale;
            reachTarget = t;
        }
        var food = PropHint(_food, EatStandOffArt, reachTarget);
        var home = PropHint(_home, HomeStandOffArt, reachTarget);
        var play = PropHint(_play, PlayStandOffArt, null);
        var chase = default(ApproachHint);
        if (_cursor is { ChaseAllowed: true } c && double.IsFinite(c.X) && _sim.State == MotionState.Grounded
            && Activity != PetActivity.Napping && !_frozen && Phase != AgentPhase.Crouching)
        {
            if (!c.Above)
            {
                var dx = c.X - _sim.Cx;
                chase = new ApproachHint(true, dx < 0 ? -1 : 1, Math.Max(0, Math.Abs(dx) / scale - CursorFollow.StopShortArt));
            }
            else if (!_restOnly && c.Y is { } cy && double.IsFinite(cy))
            {
                // Phase 15 D-01/D-10: an above cursor is routed through existing hop or wall machinery, never a floor chase.
                if (reachTarget is { } rt)
                    chase = new ApproachHint(true, rt.Direction, rt.ApproachPx / scale, ViaReach: true);
                else if (foundWall is { } fw && dir != 0 && !WallColumnCovered(fw))
                    chase = new ApproachHint(true, dir, dist, ViaWall: true);
            }
        }
        return new SelectionContext(left, right, dir, dist, _now >= _noSleepUntil, _previous, reachDir, reachApproach,
            _bias, food, home, chase, Activity == PetActivity.Napping ? 0 : _lookDirection, _durationScale, play);
    }

    /// <summary>Pitfall 10: a prop is offered only on the same floor or support surface, or via a reachable hop.</summary>
    private ApproachHint PropHint(PropTarget? prop, double standOffArt, ReachTarget? reach)
    {
        if (prop is not { } p || !double.IsFinite(p.Cx) || !double.IsFinite(p.FeetY)) return default;
        if (_sim.State != MotionState.Grounded || _frozen || _restOnly || Activity is PetActivity.Napping or PetActivity.SleepingInHouse
            || Phase is AgentPhase.Held or AgentPhase.Frozen or AgentPhase.Crouching) return default;
        if (FreeRoaming) return FreePropHint(p, standOffArt);
        var scale = _sim.Scale;
        if (_sim.SupportSurfaceId == p.SurfaceId && Math.Abs(p.FeetY - _sim.FeetY) <= SameFloorTolScale * scale)
        {
            var dx = p.Cx - _sim.Cx;
            return new ApproachHint(true, dx < 0 ? -1 : 1, Math.Max(0, Math.Abs(dx) / scale - standOffArt));
        }
        if (p.SurfaceId is long sid && reach is { } r && r.SurfaceId == sid)
            return new ApproachHint(true, r.Direction, r.ApproachPx / scale, true);
        return default;
    }

    /// <summary>Returns and clears the pending one-shot event.</summary>
    public AgentEvent TakeEvent()
    {
        var e = _event;
        _event = AgentEvent.None;
        return e;
    }

    public void SetFood(PropTarget? target) => _food = Finite(target);

    public void SetHome(PropTarget? target) => _home = Finite(target);

    /// <summary>Phase 7 D-17: a floor spot to walk to (an icon); never added to WorldGeometry surfaces.</summary>
    public void SetPlayTarget(PropTarget? target) => _play = Finite(target);

    private static PropTarget? Finite(PropTarget? t) => t is { } v && double.IsFinite(v.Cx) && double.IsFinite(v.FeetY) ? v : null;

    /// <summary>D-13: ends the in-house sleep; a short stun (longer when surprised) follows, then normal selection.</summary>
    public bool Wake(bool surprised = false)
    {
        if (Activity != PetActivity.SleepingInHouse) return false;
        Activity = PetActivity.None;
        _restEnd = _now;
        if (!Stun(TimeSpan.FromSeconds(surprised ? WakeSurprisedStunSeconds : WakeStunSeconds), "idle")
            && _sim.State == MotionState.Grounded && !_frozen)
            StartNext();
        _event = AgentEvent.Woke;
        return true;
    }

    private double WallGap(ClimbableWall wall) => wall.Side == WallSide.Left
        ? _sim.Cx - _sim.BodyWidthPx / 2.0 - wall.X
        : wall.X - (_sim.Cx + _sim.BodyWidthPx / 2.0);

    public void Tick(double dtSeconds)
    {
        if (!(dtSeconds > 0) || !double.IsFinite(dtSeconds)) return;
        _now += dtSeconds;
        if (Phase is AgentPhase.Frozen or AgentPhase.Held) { LastEvents = SimEvents.None; LastImpactSpeedArt = 0; return; }

        // ADR-0012: carrying the cursor through the air, the pet comes down no faster than the cursor may follow.
        _sim.AirSpeedCapPx = _prankStage == CursorPrankStage.CarryAir ? PrankCarryMaxPxPerSecond : null;
        var r = _sim.Step(dtSeconds);
        LastEvents = r.Events;
        LastImpactSpeedArt = r.ImpactSpeedArt;
        EasePrankPin(dtSeconds);
        if (_prankStage != CursorPrankStage.None && TickCursorPrank(r)) return; // the cursor prank runs its own stages
        if (_toyStage != ToyPlayStage.None && TickToy(r)) return; // toys (PetAgent.Toys.cs) run their own stages too

        switch (Phase)
        {
            case AgentPhase.Falling: TickFalling(); break;
            case AgentPhase.Resting: TickResting(); break;
            case AgentPhase.Walking:
            case AgentPhase.Running: TickWalking(r); break;
            case AgentPhase.Jumping: TickJumping(); break;
            case AgentPhase.Crouching: TickCrouching(); break;
            case AgentPhase.ClimbApproach: TickApproach(r); break;
            case AgentPhase.Clinging: TickClinging(r); break;
            case AgentPhase.Stunned: TickStunned(); break;
            case AgentPhase.FlyUp: TickFlyUp(r); break;
            case AgentPhase.GlideDown: TickGlideDown(r); break;
            case AgentPhase.WindowClimb: TickWindowClimb(r); break;
        }
        EndPerchWhenNeeded();
        if (AnswersFood && _food is not null) TryRushToFood();
        if (_homeNapSeconds > 0) TryGoHome();
        if (_bowlSpot is not null && _food is null && _homeNapSeconds <= 0) TryWaitByBowl();
        if (_visitSpot is not null) TryVisit();
    }

    /// <summary>A new request may cut into resting or wandering, never into a pose, a flight, a nap or another approach.</summary>
    private bool CanInterrupt() => !_frozen && Activity == PetActivity.None && !_eatPending && !_homePending && !_playPending
        && !_bowlWaitPending && !(WaitingByBowl && Phase == AgentPhase.Resting && _food is null)
        && !(_reachPending && _rushing) && _pendingRunDir == 0 && !_runAway && _now >= _rushRetryAt
        && Phase is AgentPhase.Resting or AgentPhase.Walking or AgentPhase.Running or AgentPhase.ClimbApproach;

    private void TryRushToFood()
    {
        if (Phase == AgentPhase.Clinging && _route == RouteKind.None)
        {
            _sim.EndClimb(DetachPushArt);
            EnterFalling();
            return;
        }
        if (!CanInterrupt()) return;
        var food = BuildContext().Food;
        if (!food.Available) return;
        Force(new BehaviorPlan(Behavior.Eat, food.Direction, food.DistanceArt, TimeSpan.FromSeconds(FoodRushSeconds), food.ViaReach));
    }

    private void TryGoHome()
    {
        if (_now >= _homeRequestEnds) { _homeNapSeconds = 0; return; }
        if (!CanInterrupt()) return;
        var home = BuildContext().Home;
        if (!home.Available) return;
        Force(new BehaviorPlan(Behavior.GoHome, home.Direction, home.DistanceArt, TimeSpan.FromSeconds(_homeNapSeconds), home.ViaReach), _homeRun);
    }

    private void Force(BehaviorPlan plan, bool run = true)
    {
        _sim.SetWalkIntent(0);
        _forcedRun = run;
        _forced = plan;
        StartNext();
    }

    public void SetBias(NeedsBias? bias) => _bias = bias;

    /// <summary>0.4.0: the species' habits (pace, and how often it runs, sits, sleeps, jumps and climbs).</summary>
    public void SetSpecies(SpeciesTraits traits)
    {
        _selector.Traits = traits;
        _sim.SpeedScale = traits.Speed;
        _sim.JumpHeightScale = double.IsFinite(traits.JumpHeight) && traits.JumpHeight > 0 ? traits.JumpHeight : 1;
    }

    /// <summary>D-10: scales Idle/Sit durations. Non-finite or non-positive input is ignored; clamped 0.25..4 (T-06-12).</summary>
    public void SetDurationScale(double scale)
    {
        if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0) return;
        _durationScale = Math.Clamp(scale, 0.25, 4.0);
    }

    public void SetCursor(int lookDirection, CursorTarget? target)
    {
        _lookDirection = Math.Sign(lookDirection);
        _cursor = target is { } t && double.IsFinite(t.X) && (!t.Above || (t.Y is { } y && double.IsFinite(y))) ? t : null;
    }

    private bool CanReact() => !_frozen && _sim.State == MotionState.Grounded
        && Phase is AgentPhase.Resting or AgentPhase.Walking or AgentPhase.Running or AgentPhase.Stunned;

    /// <summary>D-09: short Stunned phase with a logical animation (happy, idle). Refused while held, frozen or airborne.</summary>
    public bool Stun(TimeSpan duration, string anim)
    {
        if (!CanReact()) return false;
        ClearReactions();
        BeginStun(duration.TotalSeconds, anim);
        return true;
    }

    /// <summary>D-09: annoyed shake, then a run-away of at most <paramref name="run"/>, then normal selection.</summary>
    public bool Annoy(TimeSpan shake, int runDirection, TimeSpan run)
    {
        if (!CanReact()) return false;
        ClearReactions();
        BeginStun(shake.TotalSeconds, "annoyed");
        _pendingRunDir = runDirection < 0 ? -1 : 1;
        _pendingRunSeconds = Math.Max(0, run.TotalSeconds);
        return true;
    }

    /// <summary>
    /// D-16: dodge. Same gate and run-away path as <see cref="Annoy"/> but with no annoyed shake (zero-length idle stun) and
    /// no click-counter or reaction state touched. The run is clipped to the free run by the existing stunned-phase logic.
    /// </summary>
    public bool Dodge(int runDirection, TimeSpan run)
    {
        if (!CanReact()) return false;
        ClearReactions();
        BeginStun(0, "idle");
        _pendingRunDir = runDirection < 0 ? -1 : 1;
        _pendingRunSeconds = Math.Max(0, double.IsFinite(run.TotalSeconds) ? run.TotalSeconds : 0);
        return true;
    }

    /// <summary>D-05: calm Resting with the nap animation; only <see cref="EndNap"/> (or Hold, Reset, a freeze) ends it.</summary>
    public bool BeginNap()
    {
        if (!CanReact()) return false;
        ClearReactions();
        _sim.SetWalkIntent(0);
        Activity = PetActivity.Napping;
        _restEnd = double.PositiveInfinity;
        Phase = AgentPhase.Resting;
        SetAnim("nap");
        return true;
    }

    /// <param name="anim">Logical action for the wake stretch; anything outside the closed action set becomes "idle" (D-10).</param>
    public bool EndNap(string anim = "idle")
    {
        if (Activity != PetActivity.Napping) return false;
        Activity = PetActivity.None;
        _restEnd = _now;
        return Stun(TimeSpan.FromSeconds(NapStretchSeconds), ActionNames.IsAction(anim) ? anim : "idle");
    }

    // ----- Phase 14 feel entry points (additive, inert unless called) -----

    public const double ClipMinSeconds = 0.1, ClipMaxSeconds = 3.0, SitForMaxSeconds = 15.0, PounceStunSeconds = 1.0;
    private string? _pounceAnim;
    private bool _arrival;
    private bool _settled;

    /// <summary>Calm and grounded: Resting with no activity, not frozen, not chasing (D-03).</summary>
    private bool CanPlay() => !_frozen && _sim.State == MotionState.Grounded && !_chase
        && Phase == AgentPhase.Resting && Activity == PetActivity.None && !_visitSitting && !_workNap; // a peek sit or a reading nap keeps its pose

    private static bool TryClampSeconds(TimeSpan duration, double max, out double seconds)
    {
        seconds = 0;
        var s = duration.TotalSeconds;
        if (!double.IsFinite(s)) return false;
        seconds = Math.Clamp(s, ClipMinSeconds, max);
        return true;
    }

    /// <summary>One-shot clip (yawn, glance): a short Stunned pose, then normal selection. Duration is clamped to 0.1..3 s.</summary>
    public bool TryPlayClip(string anim, TimeSpan duration)
    {
        if (!ActionNames.IsAction(anim) || !CanPlay() || !TryClampSeconds(duration, ClipMaxSeconds, out var seconds)) return false;
        BeginStun(seconds, anim);
        return true;
    }

    /// <summary>Invite pose: a calm sit for the duration (clamped to 0.1..15 s).</summary>
    public bool SitFor(TimeSpan duration)
    {
        if (!CanPlay() || !TryClampSeconds(duration, SitForMaxSeconds, out var seconds)) return false;
        _sim.SetWalkIntent(0);
        EnterRest("sit", seconds);
        return true;
    }

    /// <summary>Turns the pet to face -1 (left) or +1 (right) while resting or napping; true when the facing changed.</summary>
    public bool FaceToward(int dir)
    {
        if (dir == 0 || _frozen || _sim.State != MotionState.Grounded || _chase || Phase != AgentPhase.Resting || _visitSitting || _workNap
            || Activity is not (PetActivity.None or PetActivity.Napping)) return false;
        var left = dir < 0;
        if (_facingLeft == left) return false;
        _facingLeft = left;
        return true;
    }

    /// <summary>Drowsy settle: while true, selection only ever picks Idle or Sit (no roaming, no sleep).</summary>
    public void SetSettled(bool settled) => _settled = settled;

    /// <summary>Arms a pose for the next stop-short chase end; unknown names (and null) disarm (D-10).</summary>
    public void ArmPounce(string? anim) => _pounceAnim = ActionNames.IsAction(anim) ? anim : null;

    /// <summary>True once per stop-short chase end (armed or not), then false.</summary>
    public bool TakeChaseArrival()
    {
        var a = _arrival;
        _arrival = false;
        return a;
    }

    private void BeginStun(double seconds, string anim)
    {
        _reachPending = false;
        _sim.SetWalkIntent(0);
        _stunEnd = _now + Math.Max(0, seconds);
        Phase = AgentPhase.Stunned;
        SetAnim(anim);
    }

    private void ClearReactions()
    {
        _chase = false;
        _route = RouteKind.None;
        _routeAtTarget = false;
        _runAway = false;
        _pendingRunDir = 0;
        _pendingRunSeconds = 0;
        _eatPending = false;
        _homePending = false;
        _playPending = false;
        _bowlWaitPending = false;
        WaitingByBowl = false;
        _pounceAnim = null;
        _arrival = false;
        EndWorkStates(keepRequest: false);
        EndPlayStates();
        _nextClip = null;
        Activity = PetActivity.None;
        if (InCursorPrank) _prankStage = CursorPrankStage.GaveUp; // any other reaction ends the cursor prank
        _toyStage = ToyPlayStage.None; // and any toy play (PetAgent.Toys.cs)
        _flightSpot = null; // and the flight bookkeeping (the simulation state is left to the caller)
        _wc = null; // and a window climb (ADR 0029)
        _jumpFromFeetY = double.NaN;
    }

    public void Hold()
    {
        ClearPrankPin(); // ADR-0018
        if (_frozen) return;
        ClearReactions();
        _perch = null;
        _glideBlocked = false;
        _homeNapSeconds = 0;
        _reachPending = false;
        _sim.SetWalkIntent(0);
        _sim.BeginHold();
        Phase = AgentPhase.Held;
        SetAnim("held");
    }

    public void Release(double vxArt, double vyArt, bool thrown)
    {
        ClearPrankPin(); // ADR-0018
        if (_frozen) return;
        if (FreeRoaming && !thrown) { DropInPlace(); return; }
        ClearReactions();
        _sim.SetWalkIntent(0);
        _sim.Release(vxArt, vyArt, thrown);
        _previous = null;
        EnterFalling(ontoWindows: !thrown);
        if (ExpressiveEnabled && thrown)
        {
            // LIFE-03: a distinct thrown pose, facing the throw direction.
            SetAnim("thrown");
            if (double.IsFinite(vxArt) && vxArt != 0) _facingLeft = vxArt < 0;
        }
    }

    /// <summary>D-22: a non-drag release re-places the pet where it is and rests visibly.</summary>
    public void Cancel()
    {
        ClearPrankPin(); // ADR-0018
        // ADR 0023: a click waits, like every other reaction, until a flying pet has landed.
        if (_frozen || Phase is AgentPhase.FlyUp or AgentPhase.GlideDown or AgentPhase.WindowClimb) return;
        ClearReactions();
        _sim.SetWalkIntent(0);
        _sim.Place(_sim.Cx, _sim.FeetY);
        if (_sim.State == MotionState.Grounded)
        {
            _previous = Behavior.Idle;
            EnterRest("idle", 2 + _rng.NextDouble() * 4);
        }
        else
        {
            EnterFalling();
        }
    }

    public void Reset()
    {
        ClearPrankPin(); // ADR-0018
        _previous = null;
        _reachPending = false;
        ClearReactions();
        if (_frozen) return;
        _sim.SetWalkIntent(0);
        switch (_sim.State)
        {
            case MotionState.Grounded: StartNext(); break;
            case MotionState.Airborne: EnterFalling(); break;
            case MotionState.Flying: _sim.EndFlight(); EnterFalling(); break;
        }
    }

    public void SetFrozen(bool frozen)
    {
        ClearPrankPin(); // ADR-0018
        _reachPending = false;
        ClearReactions();
        _perch = null;
        if (frozen)
        {
            _frozen = true;
            _homeNapSeconds = 0;
            _sim.SetWalkIntent(0);
            _sim.Freeze(true);
            Phase = AgentPhase.Frozen;
            return;
        }
        _frozen = false;
        _sim.Freeze(false);
        Reset();
    }

    // ----- phase handlers -----

    private void TickFalling()
    {
        switch (_sim.State)
        {
            case MotionState.Climbing:
                if (_sim.Wall is ClimbableWall w) BeginCling(w, 1 + _rng.NextDouble() * 2);
                break;
            case MotionState.Grounded:
                _glideBlocked = false;
                if (_sim.SupportSurfaceId is null) _perch = null;
                _stunEnd = _now + StunSeconds;
                _noSleepUntil = _now + NoSleepAfterLandingSeconds;
                _save = true;
                Phase = AgentPhase.Stunned;
                // D-12: a non-finite impact counts as a soft landing (T-09-07-04).
                SetAnim(FreeRoaming || !ExpressiveEnabled ? "idle"
                    : double.IsFinite(LastImpactSpeedArt) && LastImpactSpeedArt >= ExpressionTuning.ImpactHardArtPxPerS ? "land_hard" : "land");
                break;
        }
    }

    private void TickResting()
    {
        if (_sim.State == MotionState.Airborne) { EnterFalling(); return; }
        if (Activity == PetActivity.SleepingInHouse) return;
        TickVisitSit();
        if (_now >= _restEnd)
        {
            if (Activity == PetActivity.Eating)
            {
                Activity = PetActivity.None;
                _event = AgentEvent.EatCompleted;
                if (AnswersFood)
                {
                    _save = true;
                    BeginStun(HappyAfterEatSeconds, "happy");
                    return;
                }
            }
            _save = true;
            StartNext();
        }
    }

    private void TickStunned()
    {
        if (_sim.State == MotionState.Airborne) { EnterFalling(); return; }
        if (_now < _stunEnd) return;
        if (_pendingRunDir != 0 && _pendingRunSeconds > 0)
        {
            var dir = _pendingRunDir;
            var seconds = _pendingRunSeconds;
            _pendingRunDir = 0;
            _pendingRunSeconds = 0;
            var want = BehaviorSelector.RunSpeedArt * seconds * _sim.Scale;
            var dist = _sim.World.FreeRun(_sim.Cx, _sim.FeetY, _sim.BodyWidthPx, _sim.SizePx, dir, want);
            if (dist >= 1)
            {
                _walkDir = dir;
                _target = _sim.Cx + dir * Math.Min(dist, want);
                _facingLeft = dir < 0;
                _runAway = true;
                _runAwayEnd = _now + seconds;
                _sim.SetWalkIntent(dir * BehaviorSelector.RunSpeedArt);
                Phase = AgentPhase.Running;
                SetAnim("run");
                return;
            }
        }
        if (TakeNextClip()) return;
        StartNext();
    }

    private void TickWalking(StepResult r)
    {
        if (_sim.State != MotionState.Grounded)
        {
            _reachPending = false;
            _sim.SetWalkIntent(0);
            EnterFalling();
            return;
        }
        if (_chase) { TickChase(r); return; }
        if (_route == RouteKind.Hop && _reachPending && _now >= _routeApproachEnd)
        {
            // Phase 15 D-05: the hop approach is capped at the 8 s chase limit.
            _reachPending = false;
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        if (_visitPending) { TickApproachVisit(r); return; }
        if (_playMove) { TickPlayMove(r); return; } // "Pets play together" (PetAgent.PetPlay.cs)
        if (_eatPending || _homePending) { TickApproachProp(r); return; }
        if (_bowlWaitPending) { TickApproachBowl(r); return; }
        if (_playPending) { TickApproachPlay(r); return; }
        if (_runAway && _now >= _runAwayEnd)
        {
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        var reached = Reached();
        if (_reachPending && reached && (r.Events & SimEvents.HitWall) == 0)
        {
            _reachPending = false;
            _sim.SetWalkIntent(0);
            if (JumpFromTakeoff(_reachDir))
            {
                Phase = AgentPhase.Jumping;
                SetAnim("jump");
            }
            else
            {
                StartNext();
            }
            return;
        }
        if (_iconRestPending && reached && (r.Events & SimEvents.HitWall) == 0 && _iconRest is { } spot && Near(spot.Cx, spot.FeetY))
        {
            BeginIconRest(); // whole desktop: arrived on the icon, rest there
            return;
        }
        if (_windowRestPending && reached && (r.Events & SimEvents.HitWall) == 0 && _windowRest is { } top && Near(top.Cx, top.FeetY)
            && WindowRest.StillHolds(_sim.World.Surfaces, top, _sim.BodyWidthPx))
        {
            BeginWindowRest(); // whole desktop: arrived on the window top, rest there
            return;
        }
        if (reached || (r.Events & SimEvents.HitWall) != 0)
        {
            _reachPending = false;
            _sim.SetWalkIntent(0);
            _save = true;
            StartNext();
        }
    }

    /// <summary>D-12, D-13: walk to the prop; arrival starts the act, a cleared target or wall ends it silently (D-17).</summary>
    private void TickApproachProp(StepResult r)
    {
        var eat = _eatPending;
        var gone = eat ? _food is null : _home is null;
        var reached = Reached();
        if (gone || (r.Events & SimEvents.HitWall) != 0)
        {
            _eatPending = false;
            _homePending = false;
            _sim.SetWalkIntent(0);
            if (!gone) _rushRetryAt = _now + ApproachRetrySeconds;
            StartNext();
            return;
        }
        if (reached) ArriveAtProp(eat);
    }

    private void ArriveAtProp(bool eat)
    {
        _eatPending = false;
        _homePending = false;
        _sim.SetWalkIntent(0);
        _save = true;
        if (eat)
        {
            Activity = PetActivity.Eating;
            EnterRest("eat", _eatSeconds);
            return;
        }
        _homeNapSeconds = 0;
        Activity = PetActivity.SleepingInHouse;
        _restEnd = double.PositiveInfinity;
        Phase = AgentPhase.Resting;
        SetAnim("sleep");
        _event = AgentEvent.SleepEntered;
    }

    private void BeginApproachProp(BehaviorPlan plan, bool eat)
    {
        _walkDir = plan.Direction < 0 ? -1 : 1;
        _facingLeft = _walkDir < 0;
        _target = _sim.Cx + _walkDir * plan.DistanceArt * _sim.Scale;
        _eatSeconds = plan.Duration.TotalSeconds;
        _homeSeconds = eat ? 0 : plan.Duration.TotalSeconds;
        _eatPending = eat;
        _homePending = !eat;
        if (plan.DistanceArt * _sim.Scale < 1) { ArriveAtProp(eat); return; }
        StartApproachGait();
        if (FreeRoaming) GoToProp(eat ? _food : _home, eat ? EatStandOffArt : HomeStandOffArt, _rushing ? BehaviorSelector.RunSpeedArt : BehaviorSelector.WalkSpeedArt);
    }

    private void StartApproachGait()
    {
        _sim.SetWalkIntent(_walkDir * (_rushing ? BehaviorSelector.RunSpeedArt : BehaviorSelector.WalkSpeedArt));
        Phase = _rushing ? AgentPhase.Running : AgentPhase.Walking;
        SetAnim(_rushing ? "run" : "walk");
    }

    /// <summary>Icon play approach: a cleared target or wall ends it silently; arrival raises PlayArrived once.</summary>
    private void TickApproachPlay(StepResult r)
    {
        var reached = Reached();
        if (_play is null || (r.Events & SimEvents.HitWall) != 0)
        {
            _playPending = false;
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        if (reached) ArriveAtPlay();
    }

    private void ArriveAtPlay()
    {
        _playPending = false;
        _sim.SetWalkIntent(0);
        _save = true;
        _event = AgentEvent.PlayArrived;
        EnterRest("idle", PlayRestSeconds);
    }

    private void BeginApproachPlay(BehaviorPlan plan)
    {
        _walkDir = plan.Direction < 0 ? -1 : 1;
        _facingLeft = _walkDir < 0;
        _target = _sim.Cx + _walkDir * plan.DistanceArt * _sim.Scale;
        _playPending = true;
        if (plan.DistanceArt * _sim.Scale < 1) { ArriveAtPlay(); return; }
        _sim.SetWalkIntent(_walkDir * BehaviorSelector.WalkSpeedArt);
        if (FreeRoaming) GoToProp(_play, PlayStandOffArt, BehaviorSelector.WalkSpeedArt);
        Phase = AgentPhase.Walking;
        SetAnim("walk");
    }

    /// <summary>D-06: re-reads the cursor every tick; ends on stop-short, 8 s, wall, lost or non-chaseable target.</summary>
    private void TickChase(StepResult r)
    {
        if (FreeRoaming) { TickFreeChase(r); return; }
        var stop = _now >= _chaseEnd || (r.Events & SimEvents.HitWall) != 0
            || _cursor is not { ChaseAllowed: true } c || !double.IsFinite(c.X) || c.Above;
        var arrived = false;
        if (!stop)
        {
            var dx = _cursor!.Value.X - _sim.Cx;
            if (Math.Abs(dx) <= CursorFollow.StopShortArt * _sim.Scale) { stop = true; arrived = true; }
            else
            {
                var dir = dx < 0 ? -1 : 1;
                if (dir != _walkDir)
                {
                    _walkDir = dir;
                    _facingLeft = dir < 0;
                    _sim.SetWalkIntent(dir * BehaviorSelector.WalkSpeedArt);
                }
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

    /// <summary>D-08: the impulse is applied exactly when the crouch ends; a lost floor falls back to normal selection.</summary>
    private void TickCrouching()
    {
        if (_now < _crouchEnd) return;
        if (JumpFromTakeoff(_crouchDir))
        {
            Phase = AgentPhase.Jumping;
            SetAnim("jump");
        }
        else
        {
            StartNext();
        }
    }

    private void TickJumping()
    {
        if (_sim.State == MotionState.Grounded) StartNext();
        else if (_sim.State == MotionState.Climbing && _sim.Wall is ClimbableWall w) BeginCling(w, 1 + _rng.NextDouble() * 2);
        // ADR 0023: a bird that jumped off a window top does not plummet; more than a body below the takeoff it glides.
        else if (FellPastTakeoff) EnterFalling();
    }

    private void TickApproach(StepResult r)
    {
        if (_route == RouteKind.Wall)
        {
            // Phase 15 D-05: 8 s approach cap; the route lives while the target is alive (Above is not liveness).
            if (_now >= _routeApproachEnd || !TargetAlive)
            {
                _sim.SetWalkIntent(0);
                StartNext();
                return;
            }
            RefreshRouteY();
        }
        if (_sim.State != MotionState.Grounded)
        {
            _sim.SetWalkIntent(0);
            EnterFalling();
            return;
        }
        if (_sim.SupportSurfaceId is not null)
        {
            // Landed on a window during the approach: a window edge is not a wall (D-08).
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        var wall = _sim.World.FindClimbableWall(_sim.Cx, _sim.FeetY, _sim.BodyWidthPx, _sim.SizePx, ClimbReachArt * _sim.Scale);
        if (wall is not ClimbableWall w || w.Side != _approachSide)
        {
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        if (_route == RouteKind.Wall && WallColumnCovered(w))
        {
            // D-03: a visible window covers the wall column; give up and choose normally.
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        if (WallGap(w) <= WallContactPx || (r.Events & SimEvents.HitWall) != 0)
            BeginCling(w, _clingDuration);
    }

    private void TickClinging(StepResult r)
    {
        switch (_sim.State)
        {
            case MotionState.Grounded:
                StartNext();
                return;
            case MotionState.Airborne:
                EnterFalling();
                return;
            case MotionState.Climbing:
                break;
            default:
                return;
        }

        if (_route == RouteKind.Wall)
        {
            TickRouteClimb(r);
            SyncClingPose();
            return;
        }
        if (_now >= _clingEnd)
        {
            _sim.EndClimb(DetachPushArt);
            EnterFalling();
            return;
        }
        if ((r.Events & SimEvents.ClimbCapReached) != 0)
        {
            _climbDir = 1;
            _sim.SetClimbVelocity(_climbDir * ClimbSpeedArt);
            ResampleFlip();
        }
        else if (_now >= _climbFlipAt)
        {
            _climbDir = -_climbDir;
            _sim.SetClimbVelocity(_climbDir * ClimbSpeedArt);
            ResampleFlip();
        }
        SyncClingPose();
    }

    /// <summary>
    /// A pet clinging to a wall without moving shows the still "cling" pose (the climb strip held on one frame), so the paws
    /// do not keep stepping while the body stays put; it steps again ("climb") as soon as it moves up or down.
    /// </summary>
    private void SyncClingPose()
    {
        if (Phase != AgentPhase.Clinging || _sim.State != MotionState.Climbing) return;
        SetAnim(_sim.ClimbVelocityArt == 0 ? "cling" : "climb");
    }

    // ----- transitions -----

    private void SyncToSim()
    {
        switch (_sim.State)
        {
            case MotionState.Grounded: StartNext(); break;
            case MotionState.Held: Phase = AgentPhase.Held; SetAnim("held"); break;
            case MotionState.Frozen: Phase = AgentPhase.Frozen; _frozen = true; break;
            default: EnterFalling(); break;
        }
    }

    private void StartNext()
    {
        ClearIconRest();
        ClearWindowRest();
        EndWorkStates(keepRequest: true);
        EndPlayStates();
        _nextClip = null;
        WaitingByBowl = false;
        _bowlWaitPending = false;
        _reachPending = false;
        _eatPending = false;
        _homePending = false;
        _playPending = false;
        _chase = false;
        _route = RouteKind.None;
        _routeAtTarget = false;
        _runAway = false;
        var forced = _forced;
        _forced = null;
        _rushing = forced is not null && _forcedRun;
        // ADR 0023: a perch ends when the pet is off its window top; when its time is up the pet glides down instead of choosing.
        if (_sim.State == MotionState.Grounded) _glideBlocked = false;
        if (_sim.SupportSurfaceId is null) _perch = null;
        else if (forced is null && _perch is not null && (_now >= _perchUntil || !ReachWindows))
        {
            if (BeginGlideDown()) return;
            _perch = null;
        }
        var ctx0 = BuildContext();
        var plan = forced ?? (PlanOverride is { } ov ? ov(ctx0) : _selector.Next(ctx0));
        if (_restOnly)
        {
            for (var i = 0; i < 20 && plan.Kind is not (Behavior.Idle or Behavior.Sit or Behavior.Sleep); i++)
                plan = _selector.Next(BuildContext());
            if (plan.Kind is not (Behavior.Idle or Behavior.Sit or Behavior.Sleep))
                plan = new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(2 + _rng.NextDouble() * 4));
        }
        if (_settled && forced is null)
        {
            for (var i = 0; i < 20 && plan.Kind is not (Behavior.Idle or Behavior.Sit); i++)
                plan = PlanOverride is { } ov2 ? ov2(BuildContext()) : _selector.Next(BuildContext());
            if (plan.Kind is not (Behavior.Idle or Behavior.Sit))
                plan = new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(2 + _rng.NextDouble() * 4));
        }
        _previous = plan.Kind;
        var scale = _sim.Scale;
        if (plan.Kind == Behavior.Walk && forced is null && (TryBeginFlight() || TryBeginWindowClimb())) return;
        if (FreeRoaming && StartFreePlan(plan)) return;
        switch (plan.Kind)
        {
            case Behavior.Sit:
                EnterRest("sit", plan.Duration.TotalSeconds);
                break;
            case Behavior.Sleep:
                EnterRest("sleep", plan.Duration.TotalSeconds);
                if (HouseNapsEnabled && _rng.NextDouble() < HouseNapChance)
                    _napWish = TimeSpan.FromSeconds(HouseNapMinSeconds + _rng.NextDouble() * (HouseNapMaxSeconds - HouseNapMinSeconds));
                break;
            case Behavior.Walk:
            case Behavior.Run:
            {
                var run = plan.Kind == Behavior.Run;
                _walkDir = plan.Direction < 0 ? -1 : 1;
                _target = _sim.Cx + _walkDir * plan.DistanceArt * scale;
                _facingLeft = _walkDir < 0;
                _sim.SetWalkIntent(_walkDir * (run ? BehaviorSelector.RunSpeedArt : BehaviorSelector.WalkSpeedArt));
                Phase = run ? AgentPhase.Running : AgentPhase.Walking;
                SetAnim(run ? "run" : "walk");
                break;
            }
            case Behavior.Look:
                if (plan.Direction != 0) _facingLeft = plan.Direction < 0;
                EnterRest("idle", plan.Duration.TotalSeconds);
                break;
            case Behavior.Chase when plan.ViaWall:
                BeginChaseClimb(plan);
                break;
            case Behavior.Chase when !plan.ViaReach:
            {
                _walkDir = plan.Direction < 0 ? -1 : 1;
                _facingLeft = _walkDir < 0;
                _chase = true;
                _chaseEnd = _now + Math.Min(plan.Duration.TotalSeconds, CursorFollow.ChaseMaxSeconds);
                _sim.SetWalkIntent(_walkDir * BehaviorSelector.WalkSpeedArt);
                Phase = AgentPhase.Walking;
                SetAnim("walk");
                break;
            }
            case Behavior.Jump:
            {
                var dir = plan.Direction < 0 ? -1 : 1;
                if (ExpressiveEnabled)
                {
                    // D-15: anticipation for the wander jump only; Reach, Eat, GoHome and icon-play hops stay immediate.
                    _sim.SetWalkIntent(0);
                    _crouchDir = dir;
                    _crouchEnd = _now + PreJumpSeconds;
                    _facingLeft = dir < 0;
                    Phase = AgentPhase.Crouching;
                    SetAnim("jump_ant");
                    break;
                }
                if (JumpFromTakeoff(dir))
                {
                    _facingLeft = dir < 0;
                    Phase = AgentPhase.Jumping;
                    SetAnim("jump");
                }
                else
                {
                    EnterRest("idle", 2 + _rng.NextDouble() * 4);
                }
                break;
            }
            case Behavior.IconPlay when !plan.ViaReach:
                BeginApproachPlay(plan);
                break;
            case Behavior.IconPlay:
                EnterRest("idle", 2 + _rng.NextDouble() * 4);
                break;
            case Behavior.Eat when !plan.ViaReach:
                BeginApproachProp(plan, true);
                break;
            case Behavior.GoHome when !plan.ViaReach:
                BeginApproachProp(plan, false);
                break;
            case Behavior.Eat:
            case Behavior.GoHome:
            case Behavior.Reach:
            case Behavior.Chase:
            {
                var dir = plan.Direction < 0 ? -1 : 1;
                _reachDir = dir;
                _facingLeft = dir < 0;
                if (plan.Kind == Behavior.Chase)
                {
                    // Phase 15 hop route: only reached with ViaReach; the approach is capped at the 8 s chase limit.
                    _route = RouteKind.Hop;
                    _routeApproachEnd = _now + CursorFollow.ChaseMaxSeconds;
                }
                if (plan.DistanceArt * scale < 1)
                {
                    if (JumpFromTakeoff(dir))
                    {
                        Phase = AgentPhase.Jumping;
                        SetAnim("jump");
                    }
                    else
                    {
                        _route = RouteKind.None;
                        EnterRest("idle", 2 + _rng.NextDouble() * 4);
                    }
                    break;
                }
                _walkDir = dir;
                _target = _sim.Cx + dir * plan.DistanceArt * scale;
                StartApproachGait();
                _reachPending = true;
                break;
            }
            case Behavior.Climb:
            {
                _approachSide = plan.Direction < 0 ? WallSide.Left : WallSide.Right;
                _clingDuration = plan.Duration.TotalSeconds;
                _facingLeft = plan.Direction < 0;
                _sim.SetWalkIntent(plan.Direction * BehaviorSelector.WalkSpeedArt);
                Phase = AgentPhase.ClimbApproach;
                SetAnim("walk");
                break;
            }
            default:
                EnterRest("idle", plan.Duration.TotalSeconds);
                break;
        }
    }

    private void EnterRest(string anim, double seconds)
    {
        _restEnd = _now + seconds;
        Phase = AgentPhase.Resting;
        SetAnim(anim);
    }

    private void EnterFalling(bool ontoWindows = false)
    {
        _reachPending = false;
        ClearReactions();
        Phase = AgentPhase.Falling;
        SetAnim("fall");
        if (ShouldGlide()) BeginGlideDown(ontoWindows); // ADR 0023: a flyer's unthrown fall is a glide
    }

    /// <summary>Phase 15 wall chase: walk to the wall (capped at 8 s), cling up to 6 s, climb up only toward the cursor height.</summary>
    private void BeginChaseClimb(BehaviorPlan plan)
    {
        var dir = plan.Direction < 0 ? -1 : 1;
        _route = RouteKind.Wall;
        _routeAtTarget = false;
        _routeY = _cursor is { Y: { } y } ? y : double.NegativeInfinity;
        _routeApproachEnd = _now + CursorFollow.ChaseMaxSeconds;
        _approachSide = dir < 0 ? WallSide.Left : WallSide.Right;
        _clingDuration = ChaseClimbMaxSeconds;
        _facingLeft = dir < 0;
        _sim.SetWalkIntent(dir * BehaviorSelector.WalkSpeedArt);
        Phase = AgentPhase.ClimbApproach;
        SetAnim("walk");
    }

    private bool TargetAlive => _cursor is { ChaseAllowed: true };

    private void RefreshRouteY()
    {
        if (_cursor is { Above: true, Y: { } y } && double.IsFinite(y)) _routeY = y;
    }

    /// <summary>Wall route cling: up only until the body mid-height reaches the remembered cursor Y, hold at most 1 s, detach.</summary>
    private void TickRouteClimb(StepResult r)
    {
        if (_now >= _clingEnd || !TargetAlive || (_sim.Wall is ClimbableWall w && WallColumnCovered(w)))
        {
            _sim.EndClimb(DetachPushArt);
            EnterFalling();
            return;
        }
        RefreshRouteY();
        if (_routeAtTarget) return;
        if (_sim.FeetY - _sim.SizePx / 2.0 <= _routeY || (r.Events & SimEvents.ClimbCapReached) != 0)
        {
            _routeAtTarget = true;
            _sim.SetClimbVelocity(0);
            _clingEnd = Math.Min(_clingEnd, _now + ChaseHoldSeconds);
        }
        else
        {
            _sim.SetClimbVelocity(-ClimbSpeedArt);
        }
    }

    private void BeginCling(ClimbableWall wall, double seconds)
    {
        if (_route == RouteKind.Hop) _route = RouteKind.None;
        _reachPending = false;
        _sim.SetWalkIntent(0);
        _sim.BeginClimb(wall);
        Phase = AgentPhase.Clinging;
        SetAnim("climb");
        _facingLeft = wall.Side == WallSide.Left;
        _clingEnd = _now + seconds;
        _climbDir = -1;
        _sim.SetClimbVelocity(_climbDir * ClimbSpeedArt);
        ResampleFlip();
    }

    private void ResampleFlip() => _climbFlipAt = _now + 0.8 + _rng.NextDouble() * 0.8;

    private void SetAnim(string anim)
    {
        if (_anim == anim) return;
        _anim = anim;
        _animStart = Now;
    }
}
