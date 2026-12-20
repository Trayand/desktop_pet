using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Playful;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// Phase 11 (D-20): one pet's own state. Holds the per-pet fields (window, effects host, frame cache, skin, simulation, agent,
/// needs, expression state, blend director, drag, held, throw, glide and ride state, presentation cache, icon hold) that used to
/// live in the controller. Everything global or shared (loop, state store, props, pranks, reactions, world, tracker, pause and
/// fullscreen gates, failure budget) stays in <see cref="PetController"/>; this class reaches coordinator state only through the
/// forwarded members of the same name (D-37). The roster holds exactly one instance for now (N = 1).
/// Two-phase construction (D-20): <see cref="Create"/> builds everything that needs no window, then the coordinator calls
/// <see cref="AttachWindow"/> inside its cleanup try block. Neither phase subscribes the broadcast world events (D-39).
/// </summary>
internal sealed partial class PetInstance
{
    private readonly PetController _host;

    /// <summary>Roster index, set by <see cref="AttachWindow"/>.</summary>
    internal int Id { get; private set; }

    /// <summary>The skin name this pet currently wears.</summary>
    internal string Name => _pack.Name;

    internal LoadedPack _pack;
    internal PetWindow _window = null!;
    internal EffectsHost _fx = null!;
    internal readonly ClickReactions _clicks = new();
    internal readonly HoverReaction _hover = new();
    internal FrameCache _frames;
    internal readonly DragTracker _drag = new();
    internal readonly Stopwatch _glideWatch = new();
    internal readonly TickClock _clock = new();
    internal readonly PetSimulation _sim;
    internal readonly PetAgent _agent;
    internal readonly SupportDebounce _support = new();
    internal SurfaceSegment[] _ghost = Array.Empty<SurfaceSegment>(); // last support segment kept while loss is Pending (D-10)
    internal double _scale;
    internal int _size;
    internal int _bodyWidthPx;

    internal bool _dragging;

    // Held state (plan 03-09): throw sampling, swing as a window translation, struggle bursts.
    internal readonly ThrowEstimator _throw = new(Stopwatch.Frequency);
    internal readonly HeldSwing _swing = new();
    internal readonly StruggleSchedule _struggle = new(new Random());
    internal readonly Stopwatch _heldWatch = new();
    internal TimeSpan _holdStartProc;   // 09-11: proc-clock time the current hold began (variant pick key)
    internal bool _thrownPending;       // 09-11: a thrown release awaiting its landing (NoteThrownLanded once)
    internal PxPoint _heldTl;
    internal PxPoint _lastCursor;
    internal long _lastMoveStamp;
    internal long _swingStamp;
    internal double _cursorVx;
    internal int _lastMoveSign = 1;
    internal double _lastPresentedOffsetPx;

    internal bool _gliding;
    internal bool _glideCancelled; // a press cancelled a glide; resume it if the press turns out to be a plain click
    internal bool _glideLeft;
    internal PxPoint _glideFrom, _glideTo;
    internal bool _paused;
    internal long _lastRideStamp;
    internal bool RideActive => _lastRideStamp != 0 && Stopwatch.GetElapsedTime(_lastRideStamp).TotalMilliseconds < 120;
    internal long? _ridden; // window the tracker currently watches for ride moves (D-10)

    // Optional animations whose lazy decode failed this session (D-07): played as idle from then on.
    internal readonly HashSet<string> _brokenAnims = new();
    internal readonly ExpressionState _expr; // D-26: one per pet; emotion model and variant picks (LIFE-01, LIFE-02)
    internal readonly BlendDirector _blend; // LIFE-04: anticipation, settle, turn and idle fidget clips (presentation only)

    // REACT-02 (D-16): the dodge is decided at plain-click release only; the press just stores a flags snapshot.
    internal readonly DodgePolicy _dodge = new();
    internal readonly Random _dodgeRng = new(unchecked((int)Environment.TickCount64)); // seeded at the boundary, no env read
    internal DodgeEligibility? _pressSnapshot;
    internal bool _dodgeOn = true;
    internal TimeSpan _dodgeBusyUntil = TimeSpan.Zero;

    // Needs (plan 05-15): wall-clock tracker, UI thread only; the cadence fields travel with it.
    internal readonly NeedsTracker _needs;
    internal bool _welcomeBackPending; // consumed by 05-16
    internal long _lastNeedsSaveStamp;
    internal bool _needsDirty;

    // What is currently on screen, so unchanged presents are skipped entirely.
    internal string _shownAnim = "idle";
    internal int _shownIndex;
    internal bool _shownMirror;
    internal PxPoint _shownPos;
    internal double _shownScale;
    internal bool _hasShown;
    internal int _shownEmoteVersion;

    // Icon play hold and hop (plan 07-15): the director itself is shared and stays in the coordinator.
    internal bool _iconArrived;          // latched from AgentEvent.PlayArrived
    internal bool _iconHold;             // pet is held on top of an icon (hop, sit, push)
    internal bool _iconHopping;
    internal PxPoint _iconHopFrom, _iconHopTo;
    internal TimeSpan _iconHopStart;
    internal string _iconPose = "sit";
    internal bool _iconPoseLeft, _iconPoseFast;
    internal TimeSpan _iconPoseStart;

    // Reactions (plan 05-16). Click/hover/bubble state; never logged.
    internal bool _wasHungry;
    internal bool _sleeping;         // plan 05-19: pet window hidden, pet asleep in the house
    internal TimeSpan? _lastHouseNapAt; // proc time of the last spontaneous house nap (10 min cooldown)
    internal TimeSpan? _shakeStart;  // annoyed window jitter; a window translation only, never fed to the simulation or saved

    /// <summary>The pet's top-left corner in virtual-screen pixels.</summary>
    internal PxPoint TopLeft => _sim.TopLeft;

    /// <summary>
    /// Phase 1 of the two-phase construction (D-20): everything that needs no window. Fails early (the caller falls back to the
    /// built-in pack) if any required art is missing or corrupt.
    /// </summary>
    internal static PetInstance Create(PetController host, LoadedPack pack, NeedsTracker needs, bool welcomeBackPending,
        WorldGeometry world, double rcx, double rfeet, double scale, int size, bool restOnly,
        Action runTick, Func<DateTimeOffset> reactionNow, Action<TimeSpan> updateIconPlay)
    {
        var frames = new FrameCache(pack);
        frames.Preload(scale);
        return new PetInstance(host, pack, frames, needs, welcomeBackPending, world, rcx, rfeet, scale, size, restOnly,
            runTick, reactionNow, updateIconPlay);
    }

    private PetInstance(PetController host, LoadedPack pack, FrameCache frames, NeedsTracker needs, bool welcomeBackPending,
        WorldGeometry world, double rcx, double rfeet, double scale, int size, bool restOnly,
        Action runTick, Func<DateTimeOffset> reactionNow, Action<TimeSpan> updateIconPlay)
    {
        _host = host;
        _runTick = runTick;
        ReactionNow = reactionNow;
        UpdateIconPlay = updateIconPlay;
        _pack = pack;
        _frames = frames;
        _needs = needs;
        _welcomeBackPending = welcomeBackPending;
        _scale = scale;
        _size = size;
        _bodyWidthPx = BodyWidthFor(_scale, _size);

        var (pcx, pfeet) = world.NearestValidPlacement(rcx, rfeet, _bodyWidthPx, _size);
        _sim = new PetSimulation(PhysicsTuning.Default, world, _scale, _size, _bodyWidthPx);
        _sim.Place(pcx, pfeet); // a saved spot above the floor makes the pet fall
        _agent = new PetAgent(_sim, new BehaviorSelector(new Random()), new Random(), restOnly) { AnswersFood = true, HouseNapsEnabled = true };
        _expr = new ExpressionState(new Random(unchecked((int)Environment.TickCount64))); // D-26: seeded at the boundary, no env read
        _blend = new BlendDirector(new Random(unchecked((int)Environment.TickCount64) ^ 0x5F3759DF));
    }

    /// <summary>
    /// Phase 2 of the two-phase construction: the window, the effects host and the per-pet window events. Called by the
    /// coordinator as the first statement of its cleanup try block; a failure here releases whatever was created and rethrows.
    /// </summary>
    internal void AttachWindow(int index)
    {
        try
        {
            Id = index;
            _window = PetWindow.Create(registerNotifications: index == 0); // D-22: primary only
            _fx = new EffectsHost { Scale = _scale };
            _wasHungry = _needs.Current.Hunger < NeedsThresholds.Hungry;
            WireWindowEvents();
        }
        catch
        {
            AbortAttach();
            throw;
        }
    }

    /// <summary>Releases the effects host (inside a try) and then the window, both null-safe.</summary>
    internal void AbortAttach()
    {
        try { _fx?.Dispose(); } catch { }
        _window?.Dispose();
    }

    /// <summary>PR-29: collision body width comes from the idle frame's opaque bounds.</summary>
    internal int BodyWidthFor(double scale, int size)
    {
        var w = _frames.Get("idle", 0, false, scale).OpaqueBounds.Width;
        return w <= 0 ? size : Math.Clamp(w, Math.Min(8, size), size);
    }
}

// D-37: forwarded coordinator members used by the moved presentation, surface and schedule code (11-04b). Same names as in the
// controller so the moved bodies read as they did there; no declaration contains a count-pinned token.
internal sealed partial class PetInstance
{
    // ScheduleNext dependencies. ReactionNow is factory-injected with the coordinator method group (no second wall-clock read).
    private readonly Func<DateTimeOffset> ReactionNow;
    private ReactionCoordinator _react => _host.React;
    private ReactionSettings _reactSettings => _host.ReactSettings;

    internal PetAgent Agent => _agent;
    private int _iconRests; // last logged PetAgent.IconRestCount
    private int _windowRests; // last logged PetAgent.WindowRestCount
    private int _perches; // last logged PetAgent.PerchCount

    // D-22 / D-38: this pet's request slot into the one merged loop request (bound by the coordinator after the loop exists).
    private LoopSlot _loop = null!;
    internal LoopSlot Loop => _loop;
    internal void BindLoop(LoopSlot slot) => _loop = slot;
    private DisconnectLockFallback _disconnectFallback => _host.HostDisconnectFallback;
    private TimeSpan? _lastScheduledWait; // per-pet: each pet records its own wait
    private bool _diagOn => _host.HostDiagOn;
    private bool PropsMoving => _host.HostPropsMoving;
    private PrankTickInfo _prankInfo => _host.HostPrankInfo;
    private TimeSpan? UntilRevalidate() => _host.HostUntilRevalidate();
    private TimeSpan? UntilPrankDue() => _host.HostUntilPrankDue();
    private TimeSpan? NeedsSaveDelay() => _host.HostNeedsSaveDelay();
    private TimeSpan? IconPlayDeadline() => _host.HostIconPlayDeadline();

    // Presentation and surfaces dependencies.
    private double _lastFrameMs { get => _host.HostLastFrameMs; set => _host.HostLastFrameMs = value; }
    private Queue<long> _presentStamps => _host.HostPresentStamps;
    private FrameBuffer? _lastFrame { get => _host.HostLastFrame; set => _host.HostLastFrame = value; }
    private bool _firstPresentedRaised => _host.HostFirstPresentedRaised;
    private void RaiseDiagnostics() => _host.HostRaiseDiagnostics();
    private void LogOnce(string what, Exception ex) => _host.HostLogOnce(what, ex);
    private IReadOnlyList<WindowFacts> _facts { get => _host.HostFacts; set => _host.HostFacts = value; }
    private WorldGeometry _baseWorld => _host.HostBaseWorld;
    private IReadOnlyList<SurfaceSegment> _surfaces { get => _host.HostSurfaces; set => _host.HostSurfaces = value; }
    private ShowDesktopDetector _showDesktop => _host.HostShowDesktop;
    private SoundPlayer _sound => _host.HostSound;
    private TopmostReraise _topmost => _host.HostTopmost;
    private RevalidateSchedule _schedule => _host.HostSchedule;
    private void EvaluateFullscreen() => _host.HostEvaluateFullscreen();
    private void FeedWindowReaction() => _host.HostFeedWindowReaction();
    private void RecoverIfInvalid(bool animate) => _host.HostRecoverIfInvalid(this, animate);
}

// D-37(f): the per-pet tick body (11-04b). The coordinator Tick keeps the global gates, reactions, effects, revalidation,
// input cadence and pranks, and calls this once per pet.
internal sealed partial class PetInstance
{
    // Wired by the coordinator (real private method there); declared without the call text so the icon-play guard reads the
    // call below. No `return;` may follow the UpdateIconPlay call in this method (IconPlayWiringGuardTests).
    private readonly Action<TimeSpan> UpdateIconPlay;

    private PropsHost? _props => _host.HostProps;
    private ActivityProfile _activity => _host.HostActivity;
    private void WakePet(bool surprised) => _host.HostWakePet(this, surprised);
    private void HandleAgentEvents(TimeSpan now) => _host.HostHandleAgentEvents(this, now);
    private void SyncRiddenWindow() => _host.HostSyncRiddenWindow();
    private void UpdateScaleFromAnchor() => _host.HostUpdateScaleFromAnchor(this);
    private void MaybeSave() => _host.HostMaybeSave(this);
    private void TickIconHold(TimeSpan now) => _host.HostTickIconHold(now);
    private void PresentIconPose(TimeSpan now) => _host.HostPresentIconPose(now);

    /// <summary>Moved from the controller Tick: the sleeping, gliding, dragging, icon-hold and normal branches for this pet.</summary>
    internal void Tick(TimeSpan now)
    {
        // D-22: while the pet is pressed nothing is simulated or presented (the held frame appears after the drag threshold).
        if (_sleeping)
        {
            // D-13/T-05-53: wake on tracker wake or when the agent lost its sleep state (e.g. Reset on resume),
            // so the hidden pet window can never stay hidden by accident. No movement tick while asleep.
            if (_needs.SleepWakeDue || _agent.Activity != PetActivity.SleepingInHouse) WakePet(surprised: false);
        }
        else if (_gliding)
        {
            TickGlide();
        }
        else if (_dragging)
        {
            StepHeld();
            RenderHeld();
        }
        else if (_iconHold && !_drag.IsPressed && !_paused)
        {
            _clock.NextDtSeconds(_proc.Elapsed); // keep dt fresh so the release does not see a catch-up step
            TickIconHold(now);
            AfterMainPresent(now);
        }
        else if (!_drag.IsPressed)
        {
            var dt =_clock.NextDtSeconds(_proc.Elapsed);
            if (_paused)
            {
                _agent.ClearPrankPin(); // ADR-0018: a paused pet is drawn where its body is, and stays there
                ShowPaused();
            }
            else
            {
                // Self-heal: a click/release path may have left a tray-frozen agent unfrozen.
                if (_trayGate.IsFrozen && _agent.Phase != AgentPhase.Frozen) _agent.SetFrozen(true);
                // D-17: the controller only supplies targets and bias; the agent decides when to eat or go home.
                if (_needs.ExpireFood(DateTimeOffset.UtcNow)) _props?.SetBowlFull(false);
                // D-02: only the bowl claimant (decided by the coordinator pass) is given the food target.
                var foodTarget = _host.HostHoldsBowl(this) && _needs.HasFood ? _host.HostFoodTargetFor(this, _props?.FoodTarget) : null;
                _agent.SetFood(foodTarget);
                // Owner feedback: a hungry pet with an empty bowl waits by it.
                _agent.SetBowlSpot(foodTarget is null && _needs.Current.Hunger < NeedsThresholds.Hungry ? _props?.BowlSpot : null);
                // D-03: only the single house occupant is given a home target; a tired pet without it naps in place (no waiting state).
                var homeTarget = _host.HostHoldsHouse(this) ? _props?.HomeTarget : null;
                _agent.SetHome(homeTarget);
                _rawBias = NeedsBias.From(_needs.Current, napping: _away.IsAway,
                    foodAvailable: foodTarget is not null,
                    homeReachable: homeTarget is not null);
                _expr.Step(_needs.Current, _away.IsAway, now);
                _agent.SetBias(_expr.Bias(_rawBias, _activity)); // D-10, D-24: emotion composed before the activity profile
                _agent.SetDurationScale(_expr.IdleScale(_activity));
                _agent.Tick(dt);
                if (_agent.LastImpactSpeedArt > 0) _expr.NoteLanding(_agent.LastImpactSpeedArt);
                if (_agent.LastImpactSpeedArt > 0) SoundLanding(_agent.LastImpactSpeedArt);
                if (_thrownPending && _agent.Phase != AgentPhase.Falling)
                {
                    // LIFE-03: a thrown release that reached Stunned notes the landing once; any other exit just clears it.
                    if (_agent.Phase == AgentPhase.Stunned) _expr.NoteThrownLanded();
                    _thrownPending = false;
                }
                HandleAgentEvents(now);
                if (_agent.IconRestCount != _iconRests) { _iconRests = _agent.IconRestCount; DesktopPet.Core.Logging.LocalLog.Default.Write("INFO", "icon rest"); } // whole desktop; no icon name or position
                if (_agent.WindowRestCount != _windowRests) { _windowRests = _agent.WindowRestCount; DesktopPet.Core.Logging.LocalLog.Default.Write("INFO", "window rest"); } // whole desktop; no window id, title or position
                if (_agent.PerchCount != _perches) { _perches = _agent.PerchCount; DesktopPet.Core.Logging.LocalLog.Default.Write("INFO", "flight"); } // ADR 0023; no window id, title or position
                if (_agent.TakeHouseNapWish() is { } houseNap) _host.HostOfferHouseNap(this, houseNap, now);
                var chasing = _agent.IsChasing; // D-06: start the chase cooldown once per chase
                if (chasing && !_wasChasing) _follow.NoteChaseStarted(now);
                _wasChasing = chasing;
                SyncRiddenWindow();
                if (_monitors.Count > 1) UpdateScaleFromAnchor();
                if (_agent.SaveRequested)
                {
                    MaybeSave();
                    _agent.AcknowledgeSave();
                }
                UpdateIconPlay(now);
                if (_iconHold) PresentIconPose(now); else PresentView();
                AfterMainPresent(now);
            }
        }
        else if (_expr.Enabled)
        {
            // Pressed, not yet dragging: keep the emotion expiry serviced so UntilEmotionExpiry cannot spin the loop.
            _expr.Step(_needs.Current, _away.IsAway, now);
        }
    }
}
