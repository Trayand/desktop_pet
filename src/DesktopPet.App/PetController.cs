using System.Diagnostics;
using Avalonia.Threading;
using DesktopPet.Core;
using DesktopPet.Core.Multi;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Playful;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows;
using DesktopPet.Platform.Windows.Prank;
using DesktopPet.Platform.Windows.Shell;

namespace DesktopPet.App;

/// <summary>
/// UI-thread owner of the pet window: drives PetSimulation + PetAgent from the loop ticks, presents the agent view
/// through the animation chains, handles per-monitor scale, drag, pause and position persistence.
/// The loop thread (LoopHost) only posts ticks here.
/// </summary>
public sealed partial class PetController : IDisposable
{
    private static readonly TimeSpan s_fpsWindow = TimeSpan.FromSeconds(1);

    // Save when grounded only if the pet moved more than this many px since the last save, or this long passed.
    private const int SaveMinDistancePx = 8;
    private static readonly TimeSpan s_saveMinInterval = TimeSpan.FromSeconds(30);

    // D-20: the roster. Exactly one pet for now (N = 1); Primary is pet 0.
    private readonly List<PetInstance> _pets = new();
    private PetInstance Primary => _pets[0];
    private readonly StateStore _store;
    private readonly LoopHost _loop;
    private readonly Stopwatch _proc =Stopwatch.StartNew();
    private WorldGeometry _world;
    private WorldGeometry _baseWorld; // work-area union only (D-09); _world = _baseWorld + window surfaces
    private IReadOnlyList<SurfaceSegment> _surfaces = Array.Empty<SurfaceSegment>();
    private IReadOnlyList<WindowFacts> _facts = Array.Empty<WindowFacts>();
    private WindowTracker? _tracker;
    private readonly ShowDesktopDetector _showDesktop = new();
    private IReadOnlyList<MonitorInfo> _monitors;
    private LoopMerge _merge = null!;
    private TimeSpan? _lastScheduledWait => _merge?.LastRequested; // the merged wait last flushed to the loop

    // OVL-06 resilience (plan 03-10): one Revalidate funnel for every OS event.
    private readonly RevalidateSchedule _schedule = new();
    private readonly SystemPauseGate _pause = new();
    private WorldEvent _lastRevalidateReason = WorldEvent.DisplayChange;
    private readonly TrayFreezeGate _trayGate = new();

    // OVL-04 (plan 04-12): fullscreen safety for the pet. Hidden = frozen, SW_HIDE, zero loop wakeups (D-04).
    // D-21: each PetInstance owns its FullscreenGate and PetVisibility (the per-pet EffectiveHidden predicate); the coordinator reads them through the roster.
    private IReadOnlySet<int> _fsMonitors = new HashSet<int>();
    private readonly ConcealLatch _conceal = new(); // D-25: global panic and user-hide latch, once-only panic trigger
    private const FullscreenScope FsScope = FullscreenScope.ThisMonitor;

    // OVL-04 (plan 04-13): virtual desktop follow (D-01) and the one-shot topmost re-raise (D-05).
    private VirtualDesktopClient? _vd;
    private readonly TopmostReraise _topmost = new();
    private bool _followFailureLogged;



    private bool _disposed;

    // Resilience (plan 03-12): ONE shared failure budget, owned here, UI thread only (not thread-safe; the
    // AppDomain/TaskScheduler hooks in App only log and never touch it).
    private bool _fatalRaised;
    private bool _injectTickPending;
    private DispatcherTimer? _injectTimer;
    private DispatcherTimer? _alwaysTimer;

    // Pause safety ceiling (plan 03-12). D-28 pause is RETAINED: DisplayOff pauses until DisplayOn, PowerResume,
    // SessionUnlock, a display/DPI/taskbar event, or a click on the pet. The 4 h ceiling below only bounds a LOST
    // DisplayOn event; resuming after 4 h with the display still off is harmless (an idle tick, no visible output).
    // Suspend/Lock are not timed out. DESKTOPPET_PAUSE_TIMEOUT_SECONDS overrides it (tests only).
    private readonly TimeSpan _pauseTimeout;
    private readonly TimeSpan _pauseInterval;
    private DispatcherTimer? _recoveryTimer;
    private TimeSpan _displayOffSince;

    // Dev-only switches, read ONCE in the constructor (like DESKTOPPET_REST_ONLY). Neither set = no behaviour change:
    //   DESKTOPPET_FAULT_INJECT = tick | tick-always | ui-throw | task-throw | appdomain-throw | displayoff | lock-displayoff-unlock
    //     one INFO line "Fault injection active: <mode>" at construction; one one-shot ~2 s timer fires the mode.
    //   DESKTOPPET_PAUSE_TIMEOUT_SECONDS = override of the 4 h DisplayOff safety ceiling (tests only).
    private readonly string _faultMode;

    /// <summary>The single failure budget (20 failures in 30 s). Shared with App's UI-thread unhandled-exception hook.</summary>
    public FailureBudget Failures { get; } = new(20, TimeSpan.FromSeconds(30));

    /// <summary>Raised once when the failure budget is exhausted; App shuts down (plan 03-13).</summary>
    public event Action? FatalFailure;

    private string? _lastLoggedError;

    private PxPoint _lastSavedPos;
    private long _lastSaveStamp;
    private bool _hasSaved;

    // Needs (plan 05-15): wall-clock tracker, owned here, UI thread only.
    private PetStateFile _loadedState;

    /// <summary>B1: the only in-session writer of SkippedUpdateVersion and LastNotifiedVersion; applied to every save.</summary>
    public DesktopPet.Core.Update.UpdateStateOverlay UpdateState { get; }

    /// <summary>Persists the overlay values on the UI thread through the existing save path.</summary>
    public void PersistUpdateState() => Dispatcher.UIThread.Post(SaveNeedsOnly);
    private int _userScalePercent = 100; // D-09
    private bool _bubblesOn = true, _chaseOn = true;
    private ActivityLevel _activityLevel = ActivityLevel.Normal;
    // REACT-01 (D-17): the coarse reaction feed. Only clock ticks, three battery bytes and window ids go in; nothing readable is kept.
    private readonly ReactionCoordinator _react;
    private ReactionSettings _reactSettings = new(true, true, false); // defaults: time and battery on, windows off
    private readonly List<long> _reactAllIds = new();       // reused every enumeration (no per-call allocation)
    private readonly List<long> _reactCountableIds = new();
    private ActivityProfile _activity = ActivityProfile.For(ActivityLevel.Normal);
    private double ScaleFor(int dpi) => ScalePolicy.EffectiveScale(dpi, _userScalePercent);
    private int SizeFor(int dpi) => ScalePolicy.WindowSize(dpi, _userScalePercent);
    private PropsHost? _props; // plan 05-18: house and bowl; UI thread only
    // D-02, D-24: the coordinator owns the one bowl portion and the claims on the shared props (UI thread only).
    private readonly BowlFood _bowl = new BowlFood();
    private readonly PropClaims _claims = new();
    private readonly double _needsTimeScale;
    private static readonly TimeSpan s_needsSaveInterval = TimeSpan.FromSeconds(60);
    private bool NeedsNapping => Primary._paused || _pause.IsPaused;

    // Away detection and cursor look/chase (plan 05-17). A query only (GetLastInputInfo); nothing is stored or logged
    // beyond the tick: no cursor coordinate, no idle duration.
    private TimeSpan _nextInputCheckAt;

    private readonly SoundPlayer _sound = new();
    private bool _firstPresentedRaised;
    public event Action? FirstPresented;
    /// <summary>True once the first frame has been presented (the event may fire inside the constructor, before App subscribes).</summary>
    public bool HasPresented => _firstPresentedRaised;

    // Icon play (plan 07-15, ICON-01/02). READ-ONLY: this path holds only the reader; icons are never world surfaces (D-17).
    private readonly IDesktopShellReader _shell;
    private readonly ShellHealth? _iconHealth;
    private readonly IconPlayCadence? _iconCadence;
    private readonly IconPlayDirector? _iconPlay;
    private string? _lastIconReason;

    /// <summary>The read-only desktop shell (07-16 reuses the same object for the prank path).</summary>
    internal IDesktopShellReader ShellReader => _shell;

    private sealed class ProcClock : IPrankClock
    {
        private readonly Stopwatch _w;
        public ProcClock(Stopwatch w) => _w = w;
        public TimeSpan Elapsed => _w.Elapsed;
    }

    // Pranks (plan 07-16). The coordinator is constructed here but never started by the constructor (StartPranks does,
    // after App subscribes to notices). No timer, thread or hook: one deadline in the single loop slot (OVL-05).
    private readonly PrankCoordinator _prank;
    private PrankTickInfo _prankInfo = new(null, false);
    private TimeSpan? _prankDueAt;          // absolute (_proc) time of the next prank wakeup: the one extra loop deadline
    private bool _pranksStarted;
    private readonly DisconnectLockFallback _disconnectFallback = new(); // W-11: bounded stuck-disconnect-lock fallback
    private long _quietStamp = long.MinValue;
    private bool _quietValue;
    private long _fgStamp = long.MinValue;
    private bool _fgValue;
    private static readonly long s_quietCacheTicks = Stopwatch.Frequency;       // 1 s
    private static readonly long s_fgCacheTicks = Stopwatch.Frequency / 2;      // 500 ms

    // Reactions (plan 05-16). Click/hover/bubble state; never logged.
    private bool _hiShown;          // Hi bubble: first pet of the session only
    private static readonly TimeSpan s_shakeDuration = TimeSpan.FromSeconds(ShakeOffset.DurationSeconds);

    // Diagnostics (plan 04). All of this is untouched while disabled (Pitfall 7).
    private bool _diagOn;
    private readonly Queue<long> _presentStamps = new();
    private double _lastFrameMs;
    private FrameBuffer? _lastFrame;

    public event Action<PetDiagnostics>? DiagnosticsUpdated;

    public bool IsPaused => Primary._paused;

    /// <summary>settings.json confirmQuit (default true). Phase 6 adds the settings-window toggle.</summary>
    public bool ConfirmQuit { get; private set; } = true;


    /// <exception cref="Exception">Art missing or unreadable (caller shows the UI-SPEC error dialog).</exception>
    public PetController(LoadedPack pack)
    {
        if (pack is null) throw new ArgumentNullException(nameof(pack));
        _faultMode = (Environment.GetEnvironmentVariable("DESKTOPPET_FAULT_INJECT") ?? "").Trim().ToLowerInvariant();
        _pauseTimeout = int.TryParse(Environment.GetEnvironmentVariable("DESKTOPPET_PAUSE_TIMEOUT_SECONDS"), out var timeoutSeconds) && timeoutSeconds > 0
            ? TimeSpan.FromSeconds(timeoutSeconds)
            : TimeSpan.FromHours(4);
        _pauseInterval = TimeSpan.FromTicks(Math.Clamp(_pauseTimeout.Ticks, TimeSpan.FromSeconds(1).Ticks, TimeSpan.FromMinutes(5).Ticks));

        _store = new StateStore(AppPaths.DataRoot);
        PetStateFile state;
        var ctorSettings = AppSettingsFile.Defaults;
        try
        {
            _store.EnsureFilesExist();
            state = _store.LoadState();
            ctorSettings = _store.LoadSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // WR-02: an unwritable data folder is not an art problem; run with defaults (position just won't persist).
            // TODO(DIST-04): route to local log; stderr is discarded in WinExe
            Console.Error.WriteLine(ex);
            state = new PetStateFile(2, null, null);
        }
        _loadedState = state; // B3: read by 05-18 (props restore); declared here only
        UpdateState = new DesktopPet.Core.Update.UpdateStateOverlay(state.SkippedUpdateVersion, state.LastNotifiedVersion); // B1 single writer

        // D-01: dev-only needs timescale, read once, compiled out of release builds (T-05-40).
        _needsTimeScale = 1.0;
#if DEBUG
        if (double.TryParse(Environment.GetEnvironmentVariable("DESKTOPPET_NEEDS_TIMESCALE"),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ts)
            && ts >= 1 && ts <= 600)
            _needsTimeScale = ts;
#endif

        // D-19 / D-04: restore needs with the capped offline decay; position handling below is untouched.
        var savedNeeds = new Needs(
            state.Hunger ?? Needs.Initial.Hunger,
            state.Energy ?? Needs.Initial.Energy,
            state.Happiness ?? Needs.Initial.Happiness);
        DateTimeOffset? savedUtc = DateTimeOffset.TryParse(state.NeedsSavedUtc, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var parsedUtc) ? parsedUtc : null;
        var launchUtc = DateTimeOffset.UtcNow;
        var needs = NeedsTracker.Restore(savedNeeds, savedUtc, launchUtc, out var closedGap, out var welcome,
            timeScale: _needsTimeScale);
        if (closedGap >= TimeSpan.FromHours(1)) LocalLog.Default.Write("INFO", "Restored needs after closed time");

        // W7, D-24: restore the bowl food onto the one shared portion (single owner); expire it if its 30 minutes have passed.
        if (state.BowlHasFood
            && DateTimeOffset.TryParse(state.BowlFoodPlacedUtc, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var placedUtc))
        {
            _bowl.Place(placedUtc);
            if (_bowl.Expire(launchUtc))
                _loadedState = _loadedState with { BowlHasFood = false, BowlFoodPlacedUtc = null };
        }
        else if (state.BowlHasFood)
        {
            _loadedState = _loadedState with { BowlHasFood = false, BowlFoodPlacedUtc = null };
        }

        PxPoint? saved = state is { PetX: { } x, PetY: { } y } ? new PxPoint(x, y) : null;
        _monitors = MonitorProvider.GetMonitors();
        _baseWorld = BuildWorld(_monitors);
        _world = _baseWorld.WithSurfaces(_surfaces);

        // D-33: restore sized for the saved spot's own monitor, validate against the WorkArea union, then fall.
        _userScalePercent = ScalePolicy.NormalizeUserPercent(ctorSettings.PetScale); // D-09: initial size honours the saved scale
        var scale = ScaleFor(96);
        var size = SizeFor(96);
        var (rcx, rfeet, anchor) = MonitorLayoutMath.RestoreFeetCentre(_monitors, saved);
        if (anchor is not null)
        {
            scale = ScaleFor(anchor.Dpi);
            size = SizeFor(anchor.Dpi);
        }

        // DESKTOPPET_REST_ONLY=1 is a dev-only switch for the idle CPU gate (like DESKTOPPET_DATA_DIR and DESKTOPPET_PROBE).
        var restOnly = Environment.GetEnvironmentVariable("DESKTOPPET_REST_ONLY") == "1";
        // D-20 phase 1: pack preload (fails early so the caller falls back to the built-in pack), simulation, agent, expression
        // state and blend director. No window yet: RefreshWorld("startup") below still precedes every window.
        _restOnly = restOnly; // plan 11-11: extras are created with the same dev switch value
        AttachSharedBowl(needs); // D-24: every pet's tracker reads the one bowl portion
        _pets.Add(PetInstance.Create(this, pack, needs, welcome, _world, rcx, rfeet, scale, size, restOnly,
            runTick: Tick, reactionNow: ReactionNow, updateIconPlay: UpdateIconPlay));
        Primary._lastNeedsSaveStamp = Stopwatch.GetTimestamp();
        _react = new ReactionCoordinator(ReactionNow(), TimeZoneInfo.Local); // no launch greeting: boundaries before now are never fired
        // Shell seam: DESKTOPPET_SHELL=none picks the inert shell (read once, scripted smokes only). Construction does no COM work.
        _shell = DesktopShellFactory.Create();
        if (_shell is NullDesktopShell) LocalLog.Default.Write("INFO", "Shell: null (DESKTOPPET_SHELL=none)");
        if (!restOnly) // rest-only diagnostics disable icon play entirely
        {
            var iconClock = new ProcClock(_proc);
            _iconHealth = new ShellHealth(iconClock);
            _iconCadence = new IconPlayCadence(iconClock);
            _iconPlay = new IconPlayDirector(_shell, _iconHealth, _iconCadence, iconClock, new Random());
        }
        // The writer is reachable only through the factory; the guarded write paths stay refused while unverified (D-14).
        _prank = new PrankCoordinator(
            new PrankCoordinatorPorts(_shell, DesktopShellFactory.WriterOf(_shell), new WindowMover(Environment.ProcessId),
                new CursorHost(), new ForegroundProbe(), new PrankJournalStore(), new ProcClock(_proc), new Random(),
                new CursorPrankPet(this)),
            new PrankCoordinatorInputs(
                Evaluate: EvaluatePrank,
                Activity: () => _activityLevel,
                WorkAreas: () => _monitors.Select(m => m.WorkArea).ToList(),
                Occluders: () => Primary.OccludersForPrank(),
                VirtualScreen: VirtualScreenRect,
                Layout: () => LayoutSignature.Compute(_monitors, VirtualScreenRect()),
                NowUtcText: () => DateTimeOffset.UtcNow.ToString("O"),
                PetCursorTarget: PrankPetPoint,
                PetMonitorWork: PetMonitorWork,
                OwnPid: () => Environment.ProcessId));
        RefreshWorld("startup"); // logs the probe snapshot (DESKTOPPET_PROBE=1)

        // If anything below throws, the constructor never returns an object, so Dispose would never run:
        // release the window and loop thread here (WR-02). The original exception is rethrown unchanged.
        LoopHost? loop = null;
        try
        {
            Primary.AttachWindow(0);
            Primary._window.WorldEventRaised += e => Dispatcher.UIThread.Post(() => OnWorldEvent(e)); // D-28: the single funnel
            // W-11: observation only; posted to the UI thread BEFORE the mapped WorldEvent (same order as raised).
            Primary._window.SessionCodeObserved += code => Dispatcher.UIThread.Post(() => OnSessionCode(code));
            // Logoff or shutdown: Dispose may never run. Written at once, not posted: the process can end right after.
            Primary._window.SessionEnding += () => LogSkippedSounds(closing: true);
            _vd = new VirtualDesktopClient(); // UI thread, once (D-01)

            loop = new LoopHost(Tick, a => Dispatcher.UIThread.Post(a));
            _loop = loop;
            _merge = new LoopMerge(loop, () => _proc.Elapsed); // D-22: pets reach the loop only through their slot
            foreach (var p in _pets) p.BindLoop(_merge.CreateSlot());
            LoadRosterAtStartup(); // D-15, D-23: extras from pets.json (none when the file is absent), before ApplySettings reaches them
            _props = new PropsHost();
            _props.SetWanted(ctorSettings.ShowHouse, ctorSettings.ShowBowl); // before Initialize: a hidden prop never flashes
            _props.SetBalloons(ctorSettings.BalloonHouse);
            _props.Initialize(_loadedState, _world, _monitors, Primary._sim.Cx, Primary._sim.FeetY);
            if (_bowl.HasFood) _props.SetBowlFull(true); // W7: restored food shows a full bowl
            _props.Changed += GuardedSave;
            ApplySettings(ctorSettings); // D-12: single apply entry point
            _props.BowlClicked += () => Guarded("Bowl click failed", OnBowlClicked);
            _props.HouseClicked += () => Guarded("House click failed", OnHouseClicked);
            _props.BalloonsPopped += () => Guarded("Balloon pop failed", OnBalloonsPopped);
            _tracker = new WindowTracker(() => _proc.Elapsed, LocalLog.Default);
            _tracker.PendingChanged += () => ScheduleAll(); // wake a resting pet for the debounce (D-10)
            _tracker.RiddenWindowMoved += OnRiddenMoved;
            _tracker.MinimizeStarted += () => _showDesktop.OnMinimizeStart(_proc.Elapsed);
            _tracker.WindowsReturned += () => _showDesktop.OnWindowsReturned();
            _tracker.ForegroundChanged += OnForeground;
            _tracker.WindowClosed += OnWindowClosedReaction;
            RefreshSurfaces();
            Primary.PresentView();
            ApplyNeedsMode();
            ScheduleAll();
            StartFaultInjection();
        }
        catch
        {
            try { _props?.Dispose(); } catch { }
            _tracker?.Dispose();
            _vd?.Dispose();
            try { (_shell as IDisposable)?.Dispose(); } catch { }
            loop?.Dispose();
            foreach (var p in _pets) p.AbortAttach();
            throw;
        }
    }

    // ---------------------------------------------------------------- host surface for PetInstance (D-37)
    // Distinctly named internal bridges to coordinator state that moved pet code reads through same-name forwarders.
    internal SystemPauseGate HostPause => _pause;
    internal Stopwatch HostProc => _proc;
    internal WorldGeometry HostWorld { get => _world; set => _world = value; }
    internal IReadOnlyList<MonitorInfo> HostMonitors => _monitors;
    internal IReadOnlySet<int> HostFsMonitors => _fsMonitors;
    internal PrankCoordinator HostPrank => _prank;
    internal TrayFreezeGate HostTrayGate => _trayGate;
    internal bool HostChaseOn => _chaseOn;
    internal TimeSpan HostNextInputCheckAt { get => _nextInputCheckAt; set => _nextInputCheckAt = value; }
    internal void HostApplyNeedsMode() => ApplyNeedsMode();
    internal WindowTracker? HostTracker => _tracker;
    internal ActivityLevel HostActivityLevel => _activityLevel;
    internal bool HostBubblesOn => _bubblesOn;
    internal bool HostDisposed => _disposed;
    internal ref bool HostHiShown => ref _hiShown;
    internal void HostRefreshWorld(string reason) => RefreshWorld(reason);
    internal void HostAbortIconPlay(bool release) => AbortIconPlay(release);
    internal void HostOnPauseMaskChanged(PauseReason before, string what) => OnPauseMaskChanged(before, what);
    internal void HostRequestRevalidate(WorldEvent e) => RequestRevalidate(e);
    internal void HostApplyScale(PetInstance p, double scale, int size) => ApplyScale(p, scale, size);
    internal double HostScaleFor(int dpi) => ScaleFor(dpi);
    internal int HostSizeFor(int dpi) => SizeFor(dpi);
    internal bool HostTryShowBubble(PetInstance p, BubbleKey key, TimeSpan now, bool critical) => TryShowBubble(p, key, now, critical);
    internal bool HostRoutineBubbleBlocked(PetInstance p) => RoutineBubbleBlocked(p);
    internal bool HostShowNameBubble(PetInstance p, TimeSpan now) => ShowNameBubble(p, now);
    internal ReactionCoordinator React => _react;
    internal ReactionSettings ReactSettings => _reactSettings;
    internal DisconnectLockFallback HostDisconnectFallback => _disconnectFallback;
    internal bool HostDiagOn => _diagOn;
    internal bool HostPropsMoving => PropsMoving;
    internal PrankTickInfo HostPrankInfo => _prankInfo;
    internal TimeSpan? HostUntilRevalidate() => UntilRevalidate();
    internal TimeSpan? HostUntilPrankDue() => UntilPrankDue();
    internal TimeSpan? HostNeedsSaveDelay() => NeedsSaveDelay();
    internal TimeSpan? HostIconPlayDeadline() => IconPlayDeadline();
    internal double HostLastFrameMs { get => _lastFrameMs; set => _lastFrameMs = value; }
    internal Queue<long> HostPresentStamps => _presentStamps;
    internal FrameBuffer? HostLastFrame { get => _lastFrame; set => _lastFrame = value; }
    internal bool HostFirstPresentedRaised => _firstPresentedRaised;
    internal void HostRaiseDiagnostics() => RaiseDiagnostics();
    internal void HostLogOnce(string what, Exception ex) => LogOnce(what, ex);
    internal IReadOnlyList<WindowFacts> HostFacts { get => _facts; set => _facts = value; }
    internal WorldGeometry HostBaseWorld => _baseWorld;
    internal IReadOnlyList<SurfaceSegment> HostSurfaces { get => _surfaces; set => _surfaces = value; }
    internal ShowDesktopDetector HostShowDesktop => _showDesktop;
    internal SoundPlayer HostSound => _sound;
    internal TopmostReraise HostTopmost => _topmost;
    internal RevalidateSchedule HostSchedule => _schedule;
    internal void HostEvaluateFullscreen() => EvaluateFullscreen();
    internal void HostFeedWindowReaction() => FeedWindowReaction();
    internal void HostRecoverIfInvalid(PetInstance p, bool animate) => RecoverIfInvalid(p, animate);
    internal PropsHost? HostProps => _props;
    internal ActivityProfile HostActivity => _activity;
    internal void HostWakePet(PetInstance p, bool surprised) => WakePet(p, surprised);
    internal void HostHandleAgentEvents(PetInstance p, TimeSpan now) => HandleAgentEvents(p, now);
    internal void HostSyncRiddenWindow() => SyncRiddenWindow();
    internal void HostUpdateScaleFromAnchor(PetInstance p) => UpdateScaleFromAnchor(p);
    internal void HostMaybeSave(PetInstance p) { if (ReferenceEquals(p, Primary)) MaybeSave(); } // extras persist with the roster write (BuildExtraRecords)
    internal void HostTickIconHold(TimeSpan now) => TickIconHold(now);
    internal void HostPresentIconPose(TimeSpan now) => PresentIconPose(now);
    internal void HostRaiseFirstPresented()
    {
        _firstPresentedRaised = true;
        try { FirstPresented?.Invoke(); } catch (Exception ex) { ReportFailure("FirstPresented handler failed", ex); }
    }

    /// <summary>D-37(a): the input query for every pet (unconditional; the cadence gate stays in Tick).</summary>
    /// <summary>D-37(a): the per-pet loop-input build for every pet. The coordinator has no ScheduleNext of its own.</summary>
    private void ScheduleAll()
    {
        if (_disposed) return;
        // D-22 / D-38: one batch, per-pet failure isolation; a failing pet requests the 100 ms retry on its own slot (one flush per tick).
        _merge.ScheduleBatch(_pets.Select(p => (p.Loop.Inner, (Action)p.ScheduleNow)).ToList(),
            ex => ReportFailure("ScheduleNext failed", ex), LoopDeadlineMerge.RetryWait);
    }

    /// <summary>D-33: one enumeration, one fullscreen evaluation and one reaction feed per refresh; then each pet recomputes its own surfaces.</summary>
    private void RefreshSurfaces()
    {
        _facts = WindowSurfaces.Enumerate();
        EvaluateFullscreen();
        FeedWindowReaction(); // D-21: ids only, once per refresh (never fed N times), before any per-pet hidden return
        foreach (var p in _pets) p.RefreshPetSurfaces();
    }

    private void PollInputAll(TimeSpan now)
    {
        foreach (var p in _pets)
        {
            try { p.PollInputNow(now); }
            catch (Exception ex) { ReportFailure("PollInput failed", ex); } // D-22: one pet's failure never stops the next
        }
    }

    private void GuardedSave()
    {
        try { SaveNeedsOnly(); }
        catch (Exception ex) { ReportFailure("Props save failed", ex); }
    }

    private void Guarded(string where, Action action)
    {
        try { action(); }
        catch (Exception ex) { ReportFailure(where, ex); }
    }

    /// <summary>D-12: a bowl click places ONE food item (ignored while food exists, paused or system-paused).</summary>
    private void OnBowlClicked()
    {
        if (_disposed || Primary._paused || _pause.IsPaused) return;
        if (_bowl.HasFood) return;
        _bowl.Place(DateTimeOffset.UtcNow);
        _props?.SetBowlFull(true);
        Primary._needsDirty = true;
        WakeForFood();
        _bowlCallUntil = _proc.Elapsed + s_callTimeout; // 0.3.1: the pet that gets the bowl may be on another monitor
        ScheduleAll();
    }

    /// <summary>Food is always answered: when every pet is asleep in the house, the sleeper comes out to eat.</summary>
    private void WakeForFood()
    {
        if (_pause.IsPaused || _pets.Any(q => !q._sleeping)) return;
        var sleeper = _pets.FirstOrDefault(q => q._sleeping && !q._paused && !q._vis.IsHidden);
        if (sleeper is not null) WakePet(sleeper, surprised: false);
    }

    /// <summary>Attaches the one shared bowl portion to a pet's tracker (D-24). Called for every pet before it is created.</summary>
    internal void AttachSharedBowl(NeedsTracker needs) => needs.AttachSharedFood(_bowl);

    internal bool HostHoldsBowl(PetInstance p) => _claims.HoldsBowl(p.Id) || _claims.SharesBowl(p.Id);

    internal bool HostHoldsHouse(PetInstance p) => _claims.HoldsHouse(p.Id);

    /// <summary>
    /// D-02, D-03: the per-pet facts the claim rules read. Hunger is a LEVEL (low means hungry). A pet asleep in the house
    /// counts as visible even while its window is hidden: it is physically inside, so the house stays its own.
    /// </summary>
    private static PetSnapshot ClaimSnapshotOf(PetInstance q) =>
        new(q.Id, q._sim.Cx, q._sim.FeetY - q._size / 2.0, q._needs.Current.Hunger,
            Visible: !q._vis.IsHidden || q._sleeping, Held: q._dragging || q._drag.IsPressed || q._iconHold,
            Asleep: q._sleeping, Tired: q._needs.Current.Energy < NeedsThresholds.Tired);

    /// <summary>
    /// The coordinator claim pass, once per tick before the per-pet ticks. The bowl goes to one claimant only while food exists
    /// (an empty list releases the claim, so the next food is offered to the hungriest pet again). The house goes to the lowest-id
    /// tired eligible pet; an occupant that is awake and no longer tired lets go so another tired pet can have it.
    /// </summary>
    private void UpdateClaims()
    {
        var snaps = new List<PetSnapshot>(_pets.Count);
        var houseSnaps = new List<PetSnapshot>(_pets.Count);
        foreach (var q in _pets)
        {
            var s = ClaimSnapshotOf(q);
            snaps.Add(s);
            var wantsHouse = s.Tired || q._agent.HeadingHome;
            houseSnaps.Add(_claims.HoldsHouse(q.Id) && !s.Asleep && !wantsHouse ? s with { Visible = false } : s with { Tired = wantsHouse });
        }
        _claims.ClaimBowl(_bowl.HasFood ? snaps : new List<PetSnapshot>());
        UpdateBowlShare(snaps); // "Pets play together": a second hungry pet eats beside the claimant
        _claims.ClaimHouse(houseSnaps);
        SyncHouseLight();
    }

    /// <summary>D-03: the house window lights up while its single occupant sleeps inside (the one SetHouseOccupied call site).</summary>
    private void SyncHouseLight()
    {
        var occupant = _claims.HouseOccupant;
        var lit = false;
        var guest = HouseGuest.Cat;
        foreach (var q in _pets)
            if (occupant == q.Id && q._sleeping)
            {
                lit = true;
                guest = HouseGuests.ForSkin(SkinNameOf(q.Id));
            }
        _props?.SetHouseOccupied(lit, guest);
    }

    /// <summary>A pet's skin name as the roster records it (pet 0: the settings skin); empty is the built-in cat.</summary>
    private string SkinNameOf(int id)
    {
        if (id == 0) return PrimarySkinName();
        foreach (var rec in _roster.Entries)
            if (rec.Id == id) return rec.Skin == BuiltInSkins.Cat ? "" : rec.Skin ?? "";
        return "";
    }

    /// <summary>
    /// D-24, Pitfall 10: a pet that hides never keeps a claim. A pet asleep inside the house keeps the house (its window is
    /// already hidden and it wakes through the sleep timer); it cannot hold the bowl while asleep.
    /// </summary>
    internal void ReleaseClaimsOnHide(PetInstance p)
    {
        if (p._sleeping) return;
        _claims.Release(p.Id);
        SyncHouseLight();
    }

    /// <summary>For the roster (plan 11-11): a removed pet frees both the bowl and the house.</summary>
    internal void ReleaseClaimsFor(int id)
    {
        _claims.Release(id);
        SyncHouseLight();
    }

    /// <summary>
    /// A spontaneous house nap: the pet's ordinary sleep wished for the house. It goes there (walking) only when the policy
    /// allows it and the house is reachable; otherwise it just keeps sleeping where it is.
    /// </summary>
    internal void HostOfferHouseNap(PetInstance p, TimeSpan nap, TimeSpan now)
    {
        if (_disposed || _pause.IsPaused || p._paused || p._vis.IsHidden || p._sleeping) return;
        if (!HouseNapPolicy.Allow(_activityLevel, now, p._lastHouseNapAt, _claims.HouseOccupant, p.Id)) return;
        if (_props?.HomeTarget is not { } home || !p._agent.CanReachProp(home)) return;
        if (_claims.HouseOccupant is null) _claims.ClaimHouse(new List<PetSnapshot> { ClaimSnapshotOf(p) with { Tired = true } });
        if (!_claims.HoldsHouse(p.Id)) return;
        p._lastHouseNapAt = now;
        p._agent.RequestHome(nap, run: false);
    }

    /// <summary>A called pet stays inside until the house is clicked again, at most this long.</summary>
    private static readonly TimeSpan s_calledNap = TimeSpan.FromMinutes(60);

    /// <summary>Clicking an occupied house brings the pet out with a stretch; clicking the empty house calls one pet in.</summary>
    private void OnHouseClicked()
    {
        if (_disposed) return;
        var sleeper = _pets.FirstOrDefault(q => q._sleeping); // D-03: the house has one occupant, so at most one pet sleeps in it
        if (sleeper is not null)
        {
            WakePet(sleeper, surprised: false);
            sleeper._agent.Stun(TimeSpan.FromSeconds(PetAgent.NapStretchSeconds), sleeper._expr.Enabled ? "fidget_stretch" : "idle");
            ScheduleAll();
            return;
        }
        if (_pause.IsPaused) return;
        var home = _props?.HomeTarget;
        var called = _pets.FirstOrDefault(q => _claims.HoldsHouse(q.Id))
            ?? (home is { } near ? _pets.FirstOrDefault(q => CanAnswerCall(q) && CanGetTo(q, near)) : null)
            ?? _pets.FirstOrDefault(CanAnswerCall);
        if (called is null || called._paused || called._vis.IsHidden) return;
        if (_claims.HouseOccupant is null) _claims.ClaimHouse(new List<PetSnapshot> { ClaimSnapshotOf(called) with { Tired = true } });
        if (!_claims.HoldsHouse(called.Id)) return;
        if (home is not null) _houseCall = (called.Id, _proc.Elapsed + s_callTimeout); // 0.3.1: it may be on another monitor
        called._agent.RequestHome(s_calledNap, run: true);
        ScheduleAll();
    }

    /// <summary>D-13: the agent entered the house. Hide the pet window, start the sleep and light the house Zz.</summary>
    private void EnterSleep(PetInstance p)
    {
        p._sleeping = true;
        p._agent.ClearPrankPin(); // ADR-0018
        AbortIconPlay(release: false);
        p._fx.HideAll(silentQuitAbort: true);
        p._window.SetVisible(false);
        p._hasShown = false;
        p._needs.BeginSleep(DateTimeOffset.UtcNow, p._agent.HouseNapLength);
        if (_claims.HouseOccupant is null) _claims.ClaimHouse(new List<PetSnapshot> { ClaimSnapshotOf(p) with { Tired = true, Visible = true, Held = false, Asleep = false } });
        SyncHouseLight();
        LocalLog.Default.Write("INFO", "sleep start");
        ScheduleAll();
    }

    /// <summary>Ends the house sleep (tracker wake, house click, or self-heal). No-op when not sleeping.</summary>
    private void WakePet(PetInstance p, bool surprised)
    {
        if (!p._sleeping) return;
        p._sleeping = false;
        p._needs.EndSleep(DateTimeOffset.UtcNow);
        _claims.Release(p.Id); // D-24: the house is free again for the next tired pet
        SyncHouseLight();
        p._agent.Wake(surprised);
        p._needsDirty = true;
        p._clock.Reset();
        p._hasShown = false;
        LocalLog.Default.Write("INFO", "sleep end");
        if (p._vis.CanShowWindow(sleeping: false))
        {
            p._window.SetVisible(true);
            if (surprised) p._fx.ShowEmote(Emote.Exclaim, _proc.Elapsed, TimeSpan.FromSeconds(1.5));
            p.PresentView();
        }
        ScheduleAll();
    }

    /// <summary>Drains agent events once per tick. Never starts a behaviour (D-17); only reacts to completed ones.</summary>
    private void HandleAgentEvents(PetInstance p, TimeSpan now)
    {
        AgentEvent ev;
        while ((ev = p._agent.TakeEvent()) != AgentEvent.None)
        {
            switch (ev)
            {
                case AgentEvent.EatCompleted:
                    p._expr.NoteEatCompleted();
                    p._needs.Feed(); // D-24: Feed empties the one shared portion for every pet, so food is never eaten twice
                    _props?.SetBowlFull(false);
                    _claims.Release(p.Id);
                    p._fx.ShowEmote(Emote.Heart, now, TimeSpan.FromSeconds(1.5));
                    PlayTone(ToneKind.Eat);
                    if (!RoutineBubbleBlocked(p)) TryShowBubble(p, BubbleKey.Yum, now, critical: false);
                    p._needsDirty = true;
                    break;
                case AgentEvent.SleepEntered:
                    EnterSleep(p);
                    break;
                case AgentEvent.PlayArrived:
                    p._expr.NotePlayArrived();
                    p._iconArrived = true; // consumed by UpdateIconPlay in the same tick
                    break;
            }
        }
    }

    /// <summary>D-15: hand the pet's own fullscreen monitor set to the props (null before the constructor creates them).</summary>
    private void RefreshProps()
    {
        if (_props is null) return;
        try { _props.Refresh(_world, _monitors, _fsMonitors); }
        catch (Exception ex) { ReportFailure("Props refresh failed", ex); }
    }

    private bool PropsMoving => _props is { IsAnimating: true } || ToysNeedFrames; // toys (PetController.Toys.cs) ride the same "moving" input


    // ---------------------------------------------------------------- loop

    // ---------------------------------------------------------------- failure reporting (plan 03-12)

    /// <summary>
    /// Logs a non-fatal failure (rate-bounded: first 20 per 30 s in full, then a suppressed count) and charges the
    /// shared budget; on exhaustion logs FATAL once and raises FatalFailure once. UI thread only. Never logs titles.
    /// </summary>
    public void ReportFailure(string where, Exception ex)
    {
        if (_disposed) return;
        try
        {
            var now = _proc.Elapsed;
            if (Failures.ShouldLogInFull(now))
            {
                var rolled = Failures.TakeSuppressed(); // non-zero only after the window rolled over
                if (rolled > 0) LocalLog.Default.Write("WARN", $"{rolled} failures suppressed in last 30 s");
                LocalLog.Default.Write("ERROR", where, ex);
            }
            if (Failures.RecordFailure(now) && !_fatalRaised)
            {
                _fatalRaised = true;
                var suppressed = Failures.TakeSuppressed();
                LocalLog.Default.Write("FATAL", $"Failure budget exhausted (20 in 30 s); {suppressed} failures suppressed");
                _alwaysTimer?.Stop();
                FatalFailure?.Invoke();
            }
        }
        catch
        {
            // Failure reporting must never throw back into a handler.
        }
    }

    private void Tick()
    {
        if (_disposed) return;
        if (_pause.IsPaused) { TickSystemPaused(); return; } // D-31: asleep/locked/display-off: no presents; only the W-11 fallback deadline
        if (AllPetsHidden)
        {
            TickHidden();
            return;
        }

        try
        {
            AdvanceAllNeeds(); // D-01: wall-clock integration, never per-frame accumulation (every pet's own tracker, 11-11b)
            if (NeedsSaveDelay() is { } due && due <= TimeSpan.Zero) SaveNeedsOnly();

            // OVL-06 backstop: a tick gap beyond the scheduled wait plus slack is a missed resume.
            var now = _proc.Elapsed;
            PollTimeReaction(now); // REACT-01 D-06: before TickEffects so a throwing effect tick cannot make a due boundary spin
            TickEffects(now);
            PollBatteryReaction(now); // D-22: lazy, at most every 5 minutes, only when the setting is on and every gate is open
            if (_schedule.ObserveTick(now, _lastScheduledWait))
            {
                Primary._clock.Reset();
                _schedule.Request(WorldEvent.PowerResume, now);
                _lastRevalidateReason = WorldEvent.PowerResume;
                LocalLog.Default.Write("INFO", "Revalidate: Tick gap backstop");
                Revalidate(WorldEvent.PowerResume);
                Primary._agent.Reset();
            }
            if (_schedule.TakeDuePass(now)) Revalidate(_lastRevalidateReason);
            if (now >= _nextInputCheckAt) PollInputAll(now);
            if (_tracker is not null && _tracker.TakeDue(now)) RequestRevalidate(WorldEvent.WindowsChanged);
            if (_topmost.TakeDue(now)) ReassertTopmostOnce();
            if (_trayGate.RecheckAt is { } recheckAt && now >= recheckAt) TrayRecheck(now);

            if (_injectTickPending)
            {
                _injectTickPending = false;
                throw new InvalidCastException("injected tick");
            }

            UpdateClaims(); // D-02, D-03: who may walk to the bowl and who may go home, decided once for all pets
            TickPropCalls(now);
            TickSpecies();
            try { UpdateChasePair(now); } // D-10, D-34: one pet-to-pet chase pair at a time (PetController.Chase.cs); nothing runs below two pets
            catch (Exception ex) { ReportFailure("Pair chase failed", ex); }
            try { UpdatePetPlay(now); } // "Pets play together" (PetController.PetPlay.cs); nothing runs below two pets or with it off
            catch (Exception ex) { ReportFailure("Pet play failed", ex); }
            foreach (var p in _pets) // D-37(f): the per-pet body (sleep, glide, drag, icon hold, normal) lives in PetInstance.Tick
            {
                try { p.Tick(now); }
                catch (Exception ex) { ReportFailure("Tick failed", ex); } // D-22: own try per pet, shared failure budget
            }
            TickToys(now); // PetController.Toys.cs: returns at once when no toy is out
            TickSounds(now); // PetController.Sounds.cs: snores and rare idle calls ride this tick; nothing when sounds are off

            PumpPranks();
            TickBalloonPets(); // PetController.Balloons.cs: nothing while the balloon house is off
            _props?.Step();
            if (_diagOn) RaiseDiagnostics();
        }
        catch (Exception ex)
        {
            // Keep running (plan 03-12): a failed tick is logged (rate-bounded) and the loop continues; only an
            // exhausted budget (20 in 30 s) ends the app, via FatalFailure.
            ReportFailure("Tick failed", ex);
        }
        try
        {
            ScheduleAll();
        }
        catch (Exception ex)
        {
            ReportFailure("ScheduleNext failed", ex);
            try { if (!_disposed) _loop.Schedule(TimeSpan.FromMilliseconds(100)); } catch { }
        }
    }

    /// <summary>11-11b: every pet integrates its own needs from the wall clock (one UtcNow read per pass); each marks itself dirty.</summary>
    private void AdvanceAllNeeds()
    {
        var utc = DateTimeOffset.UtcNow;
        foreach (var p in _pets)
        {
            p._needs.Advance(utc);
            p._needsDirty = true;
        }
    }

    /// <summary>D-04: a hidden pet never simulates or presents; it only services the events that detect the exit.</summary>
    private void TickHidden()
    {
        try
        {
            AdvanceAllNeeds();
            foreach (var q in _pets)
                if (q._sleeping && q._needs.SleepWakeDue) WakePet(q, surprised: false); // stays hidden by the fullscreen gate
            var t = _proc.Elapsed;
            PollTimeReaction(t); // the Hidden gate is closed here, so a due boundary is consumed and dropped (D-06)
            if (_schedule.TakeDuePass(t)) Revalidate(_lastRevalidateReason);
            if (_tracker is not null && _tracker.TakeDue(t)) RequestRevalidate(WorldEvent.WindowsChanged);
            if (_props is { IsAnimating: true } hiddenProps) hiddenProps.Step(); // a prop glide can finish while the pet is hidden
            PumpPranks(); // restore retries continue while hidden
        }
        catch (Exception ex)
        {
            ReportFailure("Hidden tick failed", ex);
        }
        try
        {
            ScheduleAll();
        }
        catch (Exception ex)
        {
            ReportFailure("ScheduleNext failed", ex);
            try { if (!_disposed) _loop.Schedule(TimeSpan.FromMilliseconds(100)); } catch { }
        }
    }

    private void LogOnce(string what, Exception ex)
    {
        var key = what + ": " + ex.Message;
        if (key == _lastLoggedError) return;
        _lastLoggedError = key;
        LocalLog.Default.Write("ERROR", what, ex);
    }


    /// <summary>D-14: follow the anchor monitor's scale with the AcceptsScaleSwitch hysteresis.</summary>
    private void UpdateScaleFromAnchor(PetInstance p)
    {
        var body = new PxPoint((int)Math.Round(p._sim.Cx), (int)Math.Round(p._sim.FeetY - p._size / 2.0));
        var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, body);
        if (mon is null) return;
        var newScale = ScaleFor(mon.Dpi);
        if (newScale == p._scale) return;
        var newSize = SizeFor(mon.Dpi);
        var tl = new PxPoint((int)Math.Round(p._sim.Cx - newSize / 2.0), (int)Math.Round(p._sim.FeetY - newSize));
        if (!MonitorLayoutMath.AcceptsScaleSwitch(mon, PxRect.FromTopLeft(tl, newSize, newSize))) return;
        ApplyScale(p, newScale, newSize);
    }

    // Throttled (D-34/D-35): only when grounded, and only if the pet moved more than SaveMinDistancePx or 30 s passed.
    private void MaybeSave()
    {
        if (Primary._sim.State != MotionState.Grounded) return;
        var p = Primary.TopLeft;
        var moved = !_hasSaved
            || Math.Abs(p.X - _lastSavedPos.X) > SaveMinDistancePx
            || Math.Abs(p.Y - _lastSavedPos.Y) > SaveMinDistancePx;
        var due = !_hasSaved || Stopwatch.GetElapsedTime(_lastSaveStamp) >= s_saveMinInterval;
        if (moved || due) SavePosition();
    }

    /// <summary>Earliest of the pending second Revalidate pass and the tray recheck.</summary>
    private TimeSpan? UntilRevalidate()
    {
        var now = _proc.Elapsed;
        var pass = _schedule.UntilPass(now);
        if (_trayGate.RecheckAt is { } at)
        {
            var tray = at - now > TimeSpan.Zero ? at - now : TimeSpan.Zero;
            pass = pass is { } p && p < tray ? p : tray;
        }
        var track = _tracker?.UntilDue(now);
        if (track is not null) pass = pass is { } q && q < track.Value ? q : track;
        var top = _topmost.UntilDue(now);
        if (top is null) return pass;
        return pass is { } r && r < top.Value ? r : top;
    }

    /// <summary>D-09: freeze on idle_0 with zero loop wakeups; the pet stays visible and draggable.</summary>
    public void SetPaused(bool paused)
    {
        if (Primary._paused == paused || _disposed) return;
        foreach (var q in _pets) q._paused = paused; // 11-11b: the user pause is global; every pet freezes on its own idle frame
        ApplyNeedsMode();
        SyncToysOnPause(); // PetController.Toys.cs: toys hide while paused
        LocalLog.Default.Write("INFO", paused ? "User pause on" : "User pause off");
        if (paused)
        {
            PrankTrigger(() => _prank.OnPause()); // D-08: user pause stops and restores pranks
            AbortIconPlay(release: true); // a visit never survives a pause
            foreach (var q in _pets)
                if (!q._dragging && !q._vis.IsHidden) q.Show(q.IdleName(), 0, false, q.TopLeft);
            ScheduleAll();
        }
        else
        {
            foreach (var q in _pets) q._clock.Reset();
            Tick();
        }
    }

    public void SetDiagnosticsEnabled(bool on)
    {
        if (_diagOn == on || _disposed) return;
        _diagOn = on;
        if (!on)
        {
            _presentStamps.Clear();
            _lastFrame = null;
        }
        else
        {
            RaiseDiagnostics();
        }
        ScheduleAll();
    }

    // ---------------------------------------------------------------- present

    private void RaiseDiagnostics()
    {
        var handler = DiagnosticsUpdated;
        if (handler is null) return;

        var now = Stopwatch.GetTimestamp();
        while (_presentStamps.Count > 0 && Stopwatch.GetElapsedTime(_presentStamps.Peek(), now) > s_fpsWindow)
            _presentStamps.Dequeue();

        var rect = PxRect.FromTopLeft(Primary._shownPos, Primary._size, Primary._size);
        var monitor = MonitorLayoutMath.FindMonitorForAnchor(_monitors, rect.Center)
                      ?? (_monitors.Count > 0 ? _monitors[0] : new MonitorInfo(0, rect, rect, 96, true));
        var opaque = _lastFrame?.OpaqueBounds ?? default;
        var mode = _lastScheduledWait is null ? LoopMode.Paused
                 : Primary._gliding || Primary._agent.View.Moving || Primary._dragging ?LoopMode.Active
                 : LoopMode.Idle;

        handler(new PetDiagnostics(
            _presentStamps.Count, _lastFrameMs, monitor, Primary._scale, Primary._shownPos, mode, rect,
            opaque.Offset(Primary._shownPos.X, Primary._shownPos.Y)));
    }

    // ---------------------------------------------------------------- mouse

    private bool RoutineBubbleBlocked(PetInstance p) => !_bubblesOn || p._dragging || p._drag.IsPressed || p._vis.IsHidden || p._paused || _pause.IsPaused;

    /// <summary>11-11b: the bubble belongs to pet p (its own effects host and window rect). D-30: only the reactions speaker greets a return.</summary>
    private bool TryShowBubble(PetInstance p, BubbleKey key, TimeSpan now, bool critical)
    {
        if (key == BubbleKey.WelcomeBack && !ReferenceEquals(p, SpeakerPet())) return false;
        var petRect = PxRect.FromTopLeft(p.TopLeft, p._size, p._size);
        var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, petRect.Center)
                  ?? (_monitors.Count > 0 ? _monitors[0] : null);
        if (mon is null) return false;
        var shown = p._fx.TryBubble(key, now, critical, critical ? false : RoutineBubbleBlocked(p), petRect, mon.WorkArea);
        if (shown) PlayTone(ToneKind.Bubble);
        return shown;
    }

    /// <summary>ADR 0010: right-click shows the pet's name. A direct user action, so the bubbles setting is ignored; hidden, paused, full-screen and dragging still block it.</summary>
    private bool ShowNameBubble(PetInstance p, TimeSpan now)
    {
        if (p._dragging || p._drag.IsPressed || p._vis.IsHidden || p._paused || _pause.IsPaused) return false;
        if (_fsMonitors.Count > 0) return false;
        var rec = _roster.Entries.FirstOrDefault(r => r.Id == p.Id);
        if (rec is null) return false;
        var petRect = PxRect.FromTopLeft(p.TopLeft, p._size, p._size);
        var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, petRect.Center)
                  ?? (_monitors.Count > 0 ? _monitors[0] : null);
        if (mon is null) return false;
        return p._fx.TryNameBubble(rec.Name ?? "", now, petRect, mon.WorkArea);
    }

    // ---------------------------------------------------------------- coarse reactions (REACT-01, plan 10-10)

    /// <summary>The one wall-clock read of the reaction feed (local time of day for the 06:00 / 22:00 boundaries).</summary>
    private static DateTimeOffset ReactionNow() => DateTimeOffset.Now;

    /// <summary>D-14: every closed gate silences every reaction kind. Same members the dodge snapshot reads.</summary>
    private ReactionGates ReactionGatesNow()
    {
        var sp = SpeakerPet(); // D-12: the per-pet gates are the speaker's (pet 0 when it is the only candidate)
        return new ReactionGates(
            Fullscreen: _fsMonitors.Count > 0 || Primary._fsGate.IsHidden, // fullscreen-only
            Hidden: _pets.All(p => p._vis.IsHidden),
            PanicLatched: _pets.Any(p => p._vis.IsPanicLatched),
            Paused: sp._paused || _pause.IsPaused,
            Away: sp._away.IsAway,
            DraggingOrPressed: sp._drag.IsPressed || sp._dragging,
            Gliding: sp._gliding,
            NappingOrSleepingOrEating: sp._sleeping || sp._agent.Activity != PetActivity.None,
            PrankBusy: _prank.Active is not null || _prank.CursorGrabActive || _prank.RestorePending,
            IconHold: sp._iconHold,
            Frozen: _trayGate.IsFrozen);
    }

    /// <summary>D-06: polled from Tick and TickHidden; a hidden pet drops the boundary because the Hidden gate is closed.</summary>
    private void PollTimeReaction(TimeSpan now)
    {
        try
        {
            var plan = _react.PollTime(ReactionNow(), now, _reactSettings, ReactionGatesNow());
            if (plan is { } p) ShowReaction(p, now);
        }
        catch (Exception ex) { ReportFailure("Reaction failed", ex); }
    }

    /// <summary>D-07 / D-22: returns at once unless the 5 minute cache says a read is due; no timer, no notification registration.</summary>
    private void PollBatteryReaction(TimeSpan now)
    {
        try
        {
            if (!_react.BatteryReadDue(now, _reactSettings, ReactionGatesNow())) return;
            if (!BatteryProbe.TryRead(out var ac, out var flag, out var percent)) return;
            var plan = _react.OnBatteryReading(new BatteryReading(ac, flag, percent), now, _reactSettings, ReactionGatesNow());
            if (plan is { } p) ShowReaction(p, now);
        }
        catch (Exception ex) { ReportFailure("Reaction failed", ex); }
    }

    /// <summary>D-21: feeds window ids only (never frames, rects or text). All ids are remembered; only floor candidates count.</summary>
    private void FeedWindowReaction()
    {
        try
        {
            _reactAllIds.Clear();
            _reactCountableIds.Clear();
            foreach (var f in _facts)
            {
                _reactAllIds.Add(f.Id);
                if (WindowSurfaceFilter.IsFloorCandidate(f) && !f.ClickThrough) _reactCountableIds.Add(f.Id);
            }
            var now = _proc.Elapsed;
            var plan = _react.OnWindows(_reactAllIds, _reactCountableIds, now, _reactSettings, ReactionGatesNow());
            if (plan is { } p) ShowReaction(p, now);
        }
        catch (Exception ex) { ReportFailure("Reaction failed", ex); }
    }

    /// <summary>10-14: a destroyed window's numeric id only (never frames, rects or text). Runs outside Tick, so it wakes the loop for the emote expiry.</summary>
    private void OnWindowClosedReaction(long id)
    {
        try
        {
            if (_disposed) return;
            var now = _proc.Elapsed;
            var plan = _react.OnWindowClosed(id, now, _reactSettings, ReactionGatesNow());
            if (plan is { } p)
            {
                ShowReaction(p, now);
                ScheduleAll();
            }
        }
        catch (Exception ex) { ReportFailure("Reaction failed", ex); }
    }

    /// <summary>D-10 / D-23: the quiet-time state is read here and only when a reaction bubble is about to show; never polled.</summary>
    private bool ReactionBubbleSuppressed()
    {
        var state = NotificationStateProbe.Read();
        return ReactionSuppression.SuppressBubble(
            state is NotificationState.QuietTime,
            state is NotificationState.Busy or NotificationState.RunningD3dFullScreen,
            state is NotificationState.PresentationMode);
    }

    /// <summary>
    /// D-19: the emotion nudge, the emote and the bubble are independent (fail soft when Expressive is off). The emote and
    /// the emotion still show when the bubble is suppressed. Log lines are fixed words only.
    /// </summary>
    private void ShowReaction(ReactionPlan plan, TimeSpan now)
    {
        try
        {
            var speaker = SpeakerPet(); // D-12: one pet speaks for a world reaction
            speaker._expr.NoteReaction(plan.Kind);
            if (plan.Emote is { } emote) speaker._fx.ShowEmote(emote, now, TimeSpan.FromSeconds(1.0));
            if (plan.Bubble is { } key && !RoutineBubbleBlocked(speaker) && !ReactionBubbleSuppressed())
                TryShowBubble(speaker, key, now, critical: false);
            switch (plan.Kind)
            {
                case ReactionKind.MorningGreeting: LocalLog.Default.Write("INFO", "React: time morning"); break;
                case ReactionKind.NightGreeting: LocalLog.Default.Write("INFO", "React: time night"); break;
                case ReactionKind.LowBattery: LocalLog.Default.Write("INFO", "React: battery low"); break;
                case ReactionKind.WindowBurst: LocalLog.Default.Write("INFO", "React: windows burst"); break;
                case ReactionKind.WindowClosed: LocalLog.Default.Write("INFO", "React: window closed"); break;
            }
        }
        catch (Exception ex) { ReportFailure("Reaction failed", ex); }
    }

    private void PlayTone(ToneKind kind)
    {
        // _previewAsked: the preview the user just switched on; a full-screen window elsewhere must not swallow it.
        if (_disposed || (!_previewAsked && (AllPetsHidden ? DropForHiddenPets() : !SoundGateOpen()))) return; // PetController.Sounds.cs: off, fullscreen, paused, locked, remote
        try { _sound.Play(kind); } catch (Exception ex) { ReportFailure("Sound failed", ex); }
    }

    /// <summary>True while the pet's "Bye! / Stay" quit bubble is open (a repeated tray Quit is then ignored).</summary>
    public bool QuitPromptActive => Primary._fx.QuitPromptActive;

    /// <summary>
    /// D-14 (UI thread only): ask "Bye! / Stay" through the pet. Returns false when the pet cannot show it safely
    /// (hidden, paused, sleeping, invisible, off-screen, or a failure); the caller then falls back to the QuitDialog.
    /// The caller decides whether confirmation is wanted (ConfirmQuit). onAborted fires once if HideAll closes the prompt.
    /// </summary>
    public bool TryShowQuitBubble(Action onBye, Action onAborted)
    {
        try
        {
            if (_disposed || Primary._paused || _pause.IsPaused || Primary._vis.IsHidden || Primary._sleeping || !Primary._window.IsVisible) return false;
            if (!_world.CoversBody(Primary._sim.Cx, Primary._sim.FeetY, Primary._bodyWidthPx, Primary._size)) return false;
            var petRect = PxRect.FromTopLeft(Primary.TopLeft, Primary._size, Primary._size);
            var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, petRect.Center)
                      ?? (_monitors.Count > 0 ? _monitors[0] : null);
            if (mon is null) return false;
            var shown = Primary._fx.ShowQuitPrompt(_proc.Elapsed, petRect, mon.WorkArea, onBye, onStay: () => { }, onAborted: onAborted);
            if (!shown) return false;
            LocalLog.Default.Write("INFO", "quit bubble");
            ScheduleAll(); // the 8 s timeout (Stay) wakes the loop through UntilEffectEnd
            return true;
        }
        catch (Exception ex)
        {
            ReportFailure("Quit bubble failed", ex);
            return false;
        }
    }

    /// <summary>Per tick: every pet expires its own effects, refreshes its state emote, shows its hungry bubble (11-11b).</summary>
    private void TickEffects(TimeSpan now)
    {
        foreach (var p in _pets) p.TickPetEffects(now);
    }

    // ---------------------------------------------------------------- icon play (plan 07-15, read-only, D-11/D-17)

    /// <summary>Drives the director once per normal tick. Every failure is budgeted and quiet; the pet carries on normally.</summary>
    private void UpdateIconPlay(TimeSpan now)
    {
        if (_iconPlay is null || _disposed) return;
        try
        {
            if (!_iconPlay.VisitActive)
            {
                // Disabled until restart (null) or not due: no work at rest, no reader call.
                if (_iconPlay.UntilNext() is not { } wait || wait > TimeSpan.Zero) return;
            }

            var mayPlay = IconPlayGate();

            PetFloor? floor = null;
            if (Primary._sim.State == MotionState.Grounded || _iconPlay.VisitActive)
            {
                var anchor = new PxPoint((int)Math.Round(Primary._sim.Cx), (int)Math.Round(Primary._sim.FeetY - Primary._size / 2.0));
                var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, anchor);
                if (mon is not null)
                    floor = new PetFloor((int)Math.Round(Primary._sim.FeetY), mon.WorkArea.Left, mon.WorkArea.Right);
            }

            // Occluders only matter when picking a target (a visit is not running), so skip the list otherwise.
            IReadOnlyList<PxRect> occluders = Array.Empty<PxRect>();
            if (!_iconPlay.VisitActive)
            {
                var list = new List<PxRect>();
                foreach (var f in _facts)
                    if (WindowSurfaceFilter.IsOccluder(f)) list.Add(f.Frame);
                occluders = list;
            }

            var inputs = new IconPlayInputs(mayPlay, floor, Primary._sim.SupportSurfaceId, occluders, Primary._size, Primary._scale,
                Primary._iconArrived, _activityLevel, Primary._sim.Cx);
            ApplyIconDirective(_iconPlay.Update(inputs), now);
            LogIconReason();
        }
        catch (Exception ex)
        {
            ReportFailure("icon play", ex);
            try { _iconPlay.Reset(); EndIconHold(release: true); } catch { }
        }
    }

    /// <summary>D-11 gate: never while hidden, paused, panic-latched, fullscreen, dragged, napping or sleeping.</summary>
    private bool IconPlayGate() =>
        !Primary._vis.IsHidden && !Primary._vis.IsPanicLatched && !Primary._paused && !_pause.IsPaused
        && !Primary._dragging && !Primary._drag.IsPressed && !Primary._gliding && !Primary._sleeping && !Primary._away.IsAway
        && !_trayGate.IsFrozen && _fsMonitors.Count == 0 && Primary._agent.Activity == PetActivity.None;

    /// <summary>The loop-slot deadline: none while the gate is closed or the pet is on a window (no spinning wakeups).</summary>
    private TimeSpan? IconPlayDeadline() =>
        _iconPlay is not null && IconPlayGate() && Primary._sim.SupportSurfaceId is null ? _iconPlay.UntilNext() : null;

    private void ApplyIconDirective(IconPlayDirective d, TimeSpan now)
    {
        if (d.ReleaseToPhysics)
        {
            EndIconHold(release: true);
            return;
        }
        if (d.TargetChanged && d.AgentTarget is { } target)
        {
            Primary._agent.SetPlayTarget(target);
            Primary._iconArrived = false;
        }
        if (d.GlideTo is { } g && !Primary._iconHold) BeginIconHold(g, now);
        if (d.Anim is { } anim && Primary._iconHold)
        {
            if (anim != Primary._iconPose || d.FastFrames != Primary._iconPoseFast) Primary._iconPoseStart = now;
            Primary._iconPose = anim;
            Primary._iconPoseLeft = d.FacingLeft;
            Primary._iconPoseFast = d.FastFrames;
        }
    }

    /// <summary>The pet arrived: hold it and hop it onto the icon top with the existing 180 ms glide curve. No world surface is added.</summary>
    private void BeginIconHold(PxPoint iconTop, TimeSpan now)
    {
        Primary._agent.Hold();
        if (Primary._agent.Phase != AgentPhase.Held)
        {
            // Could not take hold (frozen or similar): stand down quietly.
            _iconPlay?.Reset();
            EndIconHold(release: false);
            return;
        }
        Primary._iconHold = true;
        Primary._iconHopping = true;
        Primary._iconHopFrom = Primary.TopLeft;
        Primary._iconHopTo = Primary.TopLeftOf(iconTop.X, iconTop.Y);
        Primary._iconHopStart = now;
        Primary._iconPose = "jump";
        Primary._iconPoseStart = now;
        Primary._iconPoseFast = false;
    }

    /// <summary>Ends the hold. release=true drops the pet back to physics with zero velocity so it falls to the floor.</summary>
    private void EndIconHold(bool release)
    {
        var wasHold = Primary._iconHold;
        Primary._iconHold = false;
        Primary._iconHopping = false;
        Primary._iconArrived = false;
        Primary._agent.SetPlayTarget(null);
        if (wasHold && release)
        {
            Primary._agent.Release(0, 0, false);
            Primary._clock.Reset();
        }
    }

    /// <summary>A visit never survives a hide, pause, press or glide.</summary>
    private void AbortIconPlay(bool release)
    {
        if (_iconPlay is null) return;
        if (!Primary._iconHold && !_iconPlay.VisitActive) return;
        _iconPlay.Reset();
        EndIconHold(release);
    }

    private void TickIconHold(TimeSpan now)
    {
        if (Primary._agent.Phase != AgentPhase.Held)
        {
            // Something else reset the agent: stand down, nothing to release.
            _iconPlay?.Reset();
            EndIconHold(release: false);
            Primary.PresentView();
            return;
        }
        UpdateIconPlay(now);
        if (Primary._iconHold) PresentIconPose(now); else Primary.PresentView();
    }

    private void PresentIconPose(TimeSpan now)
    {
        Primary._agent.ClearPrankPin(); // ADR-0018: an icon visit draws its own positions
        var pos = Primary.TopLeft;
        if (Primary._iconHopping)
        {
            var el = now - Primary._iconHopStart;
            pos = SnapGlide.PositionAt(Primary._iconHopFrom, Primary._iconHopTo, el);
            Primary._sim.SetHeldFeet(pos.X + Primary._size / 2.0, pos.Y + Primary._size);
            if (el >= SnapGlide.Duration) Primary._iconHopping = false;
        }
        var choice = AnimationChains.For(Primary._pack, Primary._iconPose);
        var def = Primary._pack.Manifest.Animations[choice.Animation];
        var count = Primary._frames.FrameCount(choice.Animation);
        var index = choice.Hold switch
        {
            HoldKind.FirstFrame => 0,
            HoldKind.LastFrame => Math.Max(0, count - 1),
            _ => AnimationPlayer.FrameAt(now - Primary._iconPoseStart, count,
                def.Fps * choice.FpsMultiplier * (Primary._iconPoseFast ? 1.5 : 1.0), def.Loop).Index,
        };
        Primary.Show(choice.Animation, index, Facing.NeedsMirror(Primary._iconPoseLeft, Primary._pack.Manifest.FacesLeft), pos);
    }

    /// <summary>Fixed reason tokens only, once per distinct reason (never icon names, hashes or coordinates).</summary>
    private void LogIconReason()
    {
        var r = _iconHealth?.ReasonCode;
        if (r == _lastIconReason) return;
        _lastIconReason = r;
        if (r is not null) LocalLog.Default.Write("INFO", $"icon play: {r}");
    }


    /// <summary>D-12/D-13: the world is cached; refreshed only on press, release and display change, never per tick.</summary>
    private void RefreshWorld(string reason)
    {
        _monitors = MonitorProvider.GetMonitors();
        _baseWorld = BuildWorld(MonitorsForWorld());
        _world = _baseWorld.WithSurfaces(_surfaces);
        foreach (var q in _pets) q._sim.SetWorld(_world);
        if (ShellProbe.Enabled) ShellProbe.LogSnapshot(reason, _monitors);
        RefreshProps();
    }

    /// <summary>D-02: monitors with a fullscreen window are not walkable (unless hidden, or removing them would empty the world).</summary>
    private IReadOnlyList<MonitorInfo> MonitorsForWorld()
    {
        if (AllPetsHidden || _fsMonitors.Count == 0) return _monitors;
        var kept = _monitors.Where(m => !_fsMonitors.Contains(m.Index)).ToList();
        return kept.Count == 0 ? _monitors : kept;
    }

    /// <summary>True when every pet is hidden (any reason): the coordinator-level meaning of the old single-pet hidden read.</summary>
    private bool AllPetsHidden => _pets.All(p => p._vis.IsHidden);

    /// <summary>Hide reasons the prank gate sees: panic and user hide are global; fullscreen only counts when no pet is left visible.</summary>
    private HideReason PrankHideReasons()
    {
        var r = HideReason.None;
        foreach (var p in _pets) r |= p._vis.Reasons & (HideReason.Panic | HideReason.UserHide);
        if (AllPetsHidden) foreach (var p in _pets) r |= p._vis.Reasons;
        return r;
    }

    /// <summary>
    /// OVL-04 / D-03 / D-13 / D-25: decide hide/show from the latest enumeration (no SHQueryUserNotificationState polling).
    /// The fullscreen monitor set is computed ONCE per tick; each pet then decides by its own anchor monitor through its own gate.
    /// </summary>
    private void EvaluateFullscreen()
    {
        var set = FullscreenPolicy.FullscreenMonitors(_monitors, _facts);
        var anchors = new MonitorInfo?[_pets.Count];
        for (var i = 0; i < _pets.Count; i++)
        {
            var q = _pets[i];
            anchors[i] = MonitorLayoutMath.FindMonitorForAnchor(_monitors, new PxPoint((int)Math.Round(q._sim.Cx), (int)Math.Round(q._sim.FeetY - q._size / 2.0)));
        }
        if (!set.SetEquals(_fsMonitors))
        {
            var firstFullscreen = _fsMonitors.Count == 0 && set.Count > 0;
            _fsMonitors = set;
            // D-08: the first fullscreen window on ANY monitor stops pranks (separate from the pet's per-monitor hide).
            if (firstFullscreen) PrankTrigger(() => _prank.OnFullscreenStart());
            RefreshWorld("fullscreen");
        }
        RefreshProps(); // D-15: every pass, whether or not the set changed and whether or not the pet is hidden
        for (var i = 0; i < _pets.Count; i++)
        {
            var p = _pets[i];
            var anchor = anchors[i];
            var shouldHide = anchor is not null && FullscreenPolicy.ShouldHide(set, anchor.Index, FsScope);
            switch (p._fsGate.Update(shouldHide))
            {
                case GateTransition.Hide:
                    if (p._vis.Set(HideReason.Fullscreen, true) == VisibilityTransition.Hide)
                        p.EnterHidden($"Fullscreen hide: monitor {anchor!.Index}");
                    break;
                case GateTransition.Show:
                    if (p._vis.Set(HideReason.Fullscreen, false) == VisibilityTransition.Show)
                        p.ExitHidden("Fullscreen show");
                    break;
            }
        }
        SyncToysOnPause(); // toys hide with the pets at once: this runs from window events, not only from the tick
    }

    // D-03/D-04/D-07/D-25: panic and user hide are independent latches; only ShowPet clears them.
    public bool IsConcealed => _pets.Any(p => p._vis.IsConcealed);

    public bool IsPanicLatched => _pets.Any(p => p._vis.IsPanicLatched);

    /// <summary>
    /// Synchronous and idempotent; works from any state (paused, sleeping, fullscreen-hidden). Never persisted.
    /// D-36: the fan-out to every pet, prop and bubble lives inside this method; the latch makes the panic trigger fire once.
    /// </summary>
    public void Conceal(HideReason reason)
    {
        if (_disposed) return;
        if (reason != HideReason.Panic && reason != HideReason.UserHide)
            throw new ArgumentException("Conceal accepts Panic or UserHide only.", nameof(reason));
        var first = _conceal.ConcealAll(reason);
        // D-07: a panic stops every prank and restores (cursor released, windows and icons put back) BEFORE any hide work.
        if (reason == HideReason.Panic && first) PrankTrigger(() => _prank.OnPanic());
        AbortIconPlay(release: false);
        PutToysAway(reason == HideReason.Panic ? "panic" : "hide"); // PetController.Toys.cs: ball, laser and treats go away
        foreach (var p in _pets)
        {
            var t = p._vis.Set(reason, true);
            if (t == VisibilityTransition.Hide)
                p.EnterHidden(reason == HideReason.Panic ? "Panic hide" : "User hide");
        }
        _props?.SetConcealed(true);
        foreach (var p in _pets) p._fx.HideAll(silentQuitAbort: true);
        LocalLog.Default.Write("INFO", reason == HideReason.Panic ? "conceal: panic" : "conceal: user hide");
    }

    /// <summary>The only way to clear Panic and UserHide. A still-set fullscreen reason keeps a pet hidden.</summary>
    public void ShowPet()
    {
        if (_disposed) return;
        _conceal.Clear();
        var shown = new List<PetInstance>();
        foreach (var p in _pets)
            if (p._vis.ClearConcealment() == VisibilityTransition.Show) shown.Add(p);
        _props?.SetConcealed(_pets.Any(p => p._vis.IsConcealed));
        foreach (var p in shown) p.ExitHidden("Pet shown");
    }

    /// <summary>D-25 (used by plan 11-11): a pet created while panic or user hide is active starts hidden. Never shows a window.</summary>
    internal void ApplyConcealToNewPet(PetInstance pet)
    {
        if (!_conceal.ShouldStartHidden) return;
        if (_conceal.IsPanicLatched) pet._vis.Set(HideReason.Panic, true);
        if (_conceal.IsUserHidden) pet._vis.Set(HideReason.UserHide, true);
        if (pet._vis.IsHidden) pet.EnterHidden("Concealed at creation");
    }

    /// <summary>D-06 / plan 13 extension point: foreground changes. Only the desktop-shell case feeds the Win+D hold for now.</summary>
    private void OnForeground(long foregroundId, bool isDesktopShell)
    {
        try
        {
            if (_disposed) return;
            if (isDesktopShell) _showDesktop.OnDesktopForeground(_proc.Elapsed);
            NoteWorkForeground(foregroundId, isDesktopShell); // PetController.WorkWatch.cs: an opaque id and when it came to the front
            FollowDesktopIfNeeded();
            foreach (var q in _pets)
            {
                if (!q._vis.IsHidden
                    && WindowSurfaces.TryGetFacts(foregroundId, out var fgFacts)
                    && TopmostReraise.ShouldSchedule(fgFacts, PxRect.FromTopLeft(q.TopLeft, q._size, q._size), q._vis.IsHidden, q._drag.IsPressed || q._dragging))
                {
                    _topmost.Schedule(_proc.Elapsed);
                    ScheduleAll();
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            LogOnce("Foreground handling failed", ex);
        }
    }

    /// <summary>D-01: move the pet's own window to the foreground window's desktop, only when it is not on the current one. Logged once per move; a failure is logged once, never retried.</summary>
    private void FollowDesktopIfNeeded()
    {
        foreach (var p in _pets) FollowDesktopFor(p); // 11-11b: every pet window follows
    }

    private void FollowDesktopFor(PetInstance p)
    {
        if (_vd is null || _disposed || p._vis.IsHidden || _pause.IsPaused) return;
        var fg = WindowSurfaces.GetForegroundId();
        var action = VirtualDesktopFollow.Decide(_vd.IsOnCurrentDesktop(p._window.Hwnd), fg != 0);
        if (action != DesktopFollowAction.Move) return;
        if (_vd.TryMoveToDesktopOf(p._window.Hwnd, fg))
        {
            _followFailureLogged = false;
            p._hasShown = false;
            if (p._paused) p.Show(p.IdleName(), 0, false, p.TopLeft); else p.PresentView();
            LocalLog.Default.Write("INFO", "Virtual desktop follow: pet window moved to the active desktop");
        }
        else if (!_followFailureLogged)
        {
            _followFailureLogged = true;
            LocalLog.Default.Write("WARN", "Virtual desktop follow failed");
        }
    }

    /// <summary>D-05: the single re-raise. Re-checks against the CURRENT foreground; no loop, no re-schedule.</summary>
    private void ReassertTopmostOnce()
    {
        try
        {
            if (_disposed || AllPetsHidden) return;
            var id = WindowSurfaces.GetForegroundId();
            if (id == 0 || !WindowSurfaces.TryGetFacts(id, out var f)) return;
            foreach (var q in _pets)
                if (TopmostReraise.ShouldSchedule(f, PxRect.FromTopLeft(q.TopLeft, q._size, q._size), q._vis.IsHidden, q._drag.IsPressed || q._dragging))
                    q._window.ReassertTopmost();
        }
        catch (Exception ex)
        {
            LogOnce("Topmost re-raise failed", ex);
        }
    }

    /// <summary>D-10: the tracker watches exactly the window the pet stands on (one comparison per tick).</summary>
    private void SyncRiddenWindow()
    {
        var id = Primary._sim.SupportSurfaceId;
        if (id == Primary._ridden) return;
        Primary._ridden = id;
        _tracker?.SetRiddenWindow(id);
    }

    /// <summary>MOVE-04 / D-10: the ridden window moved; carry the pet and its cached floor by the same delta. No enumeration, no present here.</summary>
    private void OnRiddenMoved(long id, PxRect oldFrame, PxRect newFrame)
    {
        try
        {
            if (_disposed || _pause.IsPaused || Primary._vis.IsHidden || Primary._gliding || Primary._dragging || Primary._drag.IsPressed) return;
            if (Primary._sim.SupportSurfaceId != id || Primary._sim.State != MotionState.Grounded) return;
            if (newFrame.Width != oldFrame.Width || newFrame.Height != oldFrame.Height) return; // resize: tracker marked layout dirty
            var dx = newFrame.Left - oldFrame.Left;
            var dy = newFrame.Top - oldFrame.Top;
            if (dx == 0 && dy == 0) return;
            if (!Primary._sim.Translate(dx, dy))
            {
                _tracker?.MarkDirty(); // off the work-area union: stay put, let the debounced fall logic decide
                return;
            }
            _surfaces = SurfaceGeometry.TranslateWindow(_surfaces, id, dx, dy);
            _world = _baseWorld.WithSurfaces(_surfaces);
            Primary._sim.SetWorld(_world);
            Primary._lastRideStamp = Stopwatch.GetTimestamp();
            ScheduleAll();
        }
        catch (Exception ex)
        {
            LogOnce("Ride move failed", ex);
        }
    }

    private static bool IsWindowReason(WorldEvent e) => e is WorldEvent.WindowsChanged or WorldEvent.ForegroundChanged;

    /// <summary>
    /// D-12 / PR-26: when the shell reports an auto-hide taskbar, that edge is expanded to the monitor bounds. The
    /// expansion is a no-op when rcWork already equals rcMonitor, so correctness does not depend on the probe outcome.
    /// Known simplification (MC-42): the primary taskbar's edge is applied to every monitor.
    /// </summary>
    private static WorldGeometry BuildWorld(IReadOnlyList<MonitorInfo> monitors)
    {
        var ts = ShellProbe.ReadTaskbarState();
        var edge = ts.Known && ts.AutoHide ? TaskbarEdges.FromAbe(ts.AbeEdge) : TaskbarEdge.None;
        return WorldGeometry.FromMonitors(monitors, edge);
    }

    // ---------------------------------------------------------------- Explorer restart freeze (PR-27)

    /// <summary>
    /// Gravity is frozen while Shell_TrayWnd is absent. Depends on UNVERIFIED broadcasts (research A2/A3); if they
    /// never arrive, the next press/release/resume refreshes the world and the 500 ms recheck lifts the freeze.
    /// </summary>
    private FreezeAction ApplyTrayGate(TimeSpan now)
    {
        var action = _trayGate.Update(now, ShellProbe.IsTrayWindowPresent());
        switch (action)
        {
            case FreezeAction.Freeze:
                LocalLog.Default.Write("INFO", "Shell_TrayWnd absent: gravity frozen");
                foreach (var q in _pets) if (!q._drag.IsPressed && !q._dragging) q._agent.SetFrozen(true);
                break;
            case FreezeAction.Unfreeze:
                foreach (var q in _pets) if (!q._gliding && !q._drag.IsPressed && !q._dragging) q._agent.SetFrozen(false); // fresh selection
                break;
        }
        return action;
    }

    /// <summary>The 500 ms light recheck: one FindWindow call; a full Revalidate only when the freeze lifts.</summary>
    private void TrayRecheck(TimeSpan now)
    {
        if (_trayGate.Update(now, ShellProbe.IsTrayWindowPresent()) != FreezeAction.Unfreeze) return;
        foreach (var q in _pets) if (!q._gliding && !q._drag.IsPressed && !q._dragging) q._agent.SetFrozen(false);
        Revalidate(WorldEvent.TaskbarCreated);
    }

    /// <summary>D-12: single live-apply entry point for non-skin, non-sound settings. UI thread only; idempotent.</summary>
    public void ApplySettings(AppSettingsFile s)
    {
        if (_disposed) return;
        _settings = s;
        _traitsStale = true; // the settings hold pet 0's skin
        ConfirmQuit = s.ConfirmQuit; // D-18
        _bubblesOn = s.Bubbles;      // D-11
        if (!_bubblesOn) foreach (var p in _pets) p._welcomeBackPending = false;
        _chaseOn = s.Chase;
        foreach (var p in _pets) p._dodgeOn = s.PlayfulDodge; // REACT-02 D-01: live opt-out
        _reactSettings = new ReactionSettings(s.ReactTimeOfDay, s.ReactBattery, s.ReactWindows); // REACT-01: live
        var soundWasOn = _sound.Enabled;
        try { _sound.Configure(s.Sound?.Enabled ?? false, s.Sound?.Volume ?? 50); } catch (Exception ex) { ReportFailure("Sound configure failed", ex); }
        PreviewSoundIfTurnedOn(soundWasOn);
        _props?.SetWanted(s.ShowHouse, s.ShowBowl);
        _props?.SetBalloons(s.BalloonHouse);
        if (!s.ShowHouse) foreach (var p in _pets) WakePet(p, surprised: false); // nobody stays inside a hidden house
        if (!_chaseOn)
            foreach (var p in _pets)
            {
                var _agent = p.Agent; // D-37(d) per-pet alias
                _agent.SetCursor(0, null);
            }

        var level = ActivityProfile.Parse(s.Activity);
        if (level != _activityLevel)
        {
            _activityLevel = level;
            _activity = ActivityProfile.For(level);
            LocalLog.Default.Write("INFO", $"activity {level}");
        }
        _iconCadence?.SetActivity(level);

        // Where the pets walk (taskbar and windows, or the whole desktop): live, every pet, a new pet included. Idempotent.
        var movement = MovementModes.Parse(s.Movement);
        foreach (var p in _pets) p.Agent.SetMovementMode(movement);
        if (movement != _movement)
        {
            _movement = movement;
            LocalLog.Default.Write("INFO", $"movement {MovementModes.ToSetting(movement)}");
            ScheduleAll(); // a resting pet may now have to fall, or stop climbing
        }
        foreach (var p in _pets) WireIconRest(p); // whole desktop: icons to rest on, read lazily (a new pet included)
        foreach (var p in _pets) WireWindowRest(p); // whole desktop: window tops to rest on, from the cached window list (ADR 0011)

        foreach (var p in _pets)
        {
            // D-37(d): per-pet aliases so the pinned lines below stay textually unchanged.
            var _expr = p._expr;
            var _blend = p._blend;
            var _agent = p.Agent;
            _expr.SetEnabled(s.ExpressiveAnimations); // D-03: live, no restart
            _blend.SetEnabled(_expr.Enabled);
            _agent.ExpressiveEnabled = s.ExpressiveAnimations;
            _agent.SetDurationScale(_expr.IdleScale(_activity));
            _agent.SetBias(_expr.Bias(p._rawBias, _activity));
        }
        ApplyWorkWatch(s); // "React to how you work" (PetController.WorkWatch.cs): after Expressive, which gates it
        ApplyPetPlay(s); // "Pets play together" (PetController.PetPlay.cs): after Expressive, which gates it
        _reachWindows = s.ReachWindows; // "Pets go up onto windows" (ADR 0026): live; every tick hands it to every pet (UpdatePetPlay)

        var pct = ScalePolicy.NormalizeUserPercent(s.PetScale);
        if (pct != _userScalePercent)
        {
            _userScalePercent = pct;
            _props?.SetUserScalePercent(pct);
            LocalLog.Default.Write("INFO", $"pet scale {pct}");
            foreach (var q in _pets) // D-04: the global scale applies to every pet at its own monitor's DPI
            {
                if (q._vis.IsHidden) continue;
                var anchor = new PxPoint((int)Math.Round(q._sim.Cx), (int)Math.Round(q._sim.FeetY - q._size / 2.0));
                var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, anchor);
                var dpi = mon?.Dpi ?? 96;
                ApplyScale(q, ScaleFor(dpi), SizeFor(dpi));
                if (ReferenceEquals(q, Primary)) SavePosition(); // no-op unless grounded
                RecoverIfInvalid(q, animate: false);
            }
        }
        else _props?.SetUserScalePercent(pct);
    }

    public bool BowlHasFood => _bowl.HasFood;

    /// <summary>D-07: tray feed. Works while paused, hidden, panicked or asleep; food waits until the bowl shows.</summary>
    public bool FeedFromTray()
    {
        if (_disposed || _bowl.HasFood) return false;
        _bowl.Place(DateTimeOffset.UtcNow);
        _props?.SetBowlFull(true);
        Primary._needsDirty = true;
        WakeForFood();
        _bowlCallUntil = _proc.Elapsed + s_callTimeout;
        ScheduleAll();
        return true;
    }

    private AppSettingsFile? _settings;
    private MovementMode _movement = MovementMode.Platform;

    /// <summary>
    /// D-15/D-17/D-05: gate-backed prank evaluation (NotImplemented in Phase 6; nothing acts on Allowed).
    /// Any-monitor fullscreen for pranks and the per-monitor hide of the pet are separate rules (D-17).
    /// </summary>
    public PrankDecision EvaluatePrank(PrankKind kind) =>
        PrankEvaluation.Evaluate(kind, CheapPrankContext(kind), () => PrankEnvironmentFor(kind, refreshShell: true));

    /// <summary>Live status text under a prank toggle (D-10). The environment is only queried when it could matter.</summary>
    public string PrankStatusText(PrankKind kind) =>
        PrankStatusLine.WithCadence(
            PrankEvaluation.Status(kind, CheapPrankContext(kind), () => PrankEnvironmentFor(kind, refreshShell: false)),
            _prank.IsRunning(kind), _prank.UntilDue(kind));

    /// <summary>True when the toggle may be switched on (implemented and verified on this PC).</summary>
    public bool PrankToggleAvailable(PrankKind kind) =>
        PrankGate.IsImplemented(kind) && PrankToggleFlow.IsToggleEnabled(kind);

    private PrankContext CheapPrankContext(PrankKind kind)
    {
        var p = _settings?.Pranks;
        var toggle = kind switch
        {
            PrankKind.Icons => p?.Icons ?? false,
            PrankKind.Cursor => p?.Cursor ?? false,
            PrankKind.Windows => p?.Windows ?? false,
            _ => false,
        };
        return new PrankContext(PrankHideReasons(), Primary._paused || _pause.IsPaused || ToysOut, // toys out: pranks wait
            (_pause.Mask & PauseReason.Lock) != 0, _fsMonitors.Count > 0, toggle);
    }

    /// <summary>The expensive part of the gate context; built lazily, only after the cheap checks pass (OVL-05).</summary>
    /// <param name="refreshShell">True only on the loop thread (the gate): the UI thread never makes a shell COM call.</param>
    private PrankEnvironment PrankEnvironmentFor(PrankKind kind, bool refreshShell)
    {
        var p = _settings?.Pranks;
        var ack = kind switch
        {
            PrankKind.Icons => p?.IconsAck ?? false,
            PrankKind.Cursor => p?.CursorAck ?? false,
            PrankKind.Windows => p?.WindowsAck ?? false,
            _ => false,
        };
        var idle = IdleProbe.TryGetIdleMs(out var ms) ? TimeSpan.FromMilliseconds(ms) : TimeSpan.Zero;
        var iconSnap = kind == PrankKind.Icons ? PrankIconSnapshot(idle, refreshShell) : null; // refresh first, then read the health it reported
        var iconShell = kind == PrankKind.Icons && _iconPlay is not null
            ? ShellPreconditions.Evaluate(_iconPlay.Health.State, iconSnap)
            : IconShellState.NotReady;
        return new PrankEnvironment(
            Acknowledged: ack,
            ShellQuiet: ShellQuietCached(),
            LocalSession: !SessionProbe.IsRemote(),
            UserIdle: idle,
            ForegroundSafe: kind != PrankKind.Icons && ForegroundSafeCached(),
            IconShell: iconShell);
    }

    private DesktopSnapshot? _prankSnap;
    private TimeSpan? _prankSnapAt;

    /// <summary>
    /// The icon prank's own view of the desktop shell. It used to borrow the icon-play snapshot, which is only read when
    /// the pet decides to visit an icon (minutes apart, never while icon play is gated), so the icon prank sat at
    /// "desktop not ready" and then on a stale Align-to-grid answer. Read at most once per snapshot throttle (10 s), and only
    /// while the user is idle long enough for a prank to matter; otherwise the newest known snapshot is used.
    /// </summary>
    private DesktopSnapshot? PrankIconSnapshot(TimeSpan idle, bool refresh)
    {
        var known = _prankSnap ?? _iconPlay?.LatestSnapshot;
        if (!refresh || _iconPlay is null || idle < PrankGate.MinIdle || !_iconPlay.Health.CanAttempt()) return known;
        var now = _proc.Elapsed;
        if (_prankSnapAt is { } at && now - at < IconPlayDirector.SnapshotThrottle) return known;
        _prankSnapAt = now;
        var r = _shell.ReadSnapshot();
        _iconPlay.Health.Report(r);
        if (r.Ok && r.Snapshot is not null) _prankSnap = r.Snapshot;
        return _prankSnap ?? _iconPlay.LatestSnapshot;
    }

    private bool ShellQuietCached()
    {
        var t = Stopwatch.GetTimestamp();
        if (_quietStamp != long.MinValue && t - _quietStamp < s_quietCacheTicks) return _quietValue;
        var s = NotificationStateProbe.Read();
        _quietValue = s is not (NotificationState.Unknown or NotificationState.Busy
            or NotificationState.RunningD3dFullScreen or NotificationState.PresentationMode);
        _quietStamp = t;
        return _quietValue;
    }

    private bool ForegroundSafeCached()
    {
        var t = Stopwatch.GetTimestamp();
        if (_fgStamp != long.MinValue && t - _fgStamp < s_fgCacheTicks) return _fgValue;
        _fgValue = new ForegroundProbe().Probe() == ForegroundState.Safe;
        _fgStamp = t;
        return _fgValue;
    }

    private PxRect VirtualScreenRect()
    {
        if (_monitors.Count == 0) return new PxRect(0, 0, 0, 0);
        return new PxRect(_monitors.Min(m => m.Bounds.Left), _monitors.Min(m => m.Bounds.Top),
            _monitors.Max(m => m.Bounds.Right), _monitors.Max(m => m.Bounds.Bottom));
    }

    /// <summary>
    /// D-13: the prank actor is chosen by PetPicker.PrankActor (visible, non-held pet nearest the prank target; lowest id on ties).
    /// The cursor and monitor inputs have no target yet, so a non-finite target picks the lowest eligible id. With one pet this is
    /// pet 0, as before; when no pet is eligible the roster head is returned and the prank gate (hidden, held) blocks the prank.
    /// </summary>
    private PetInstance PrankActorPet()
    {
        var snaps = new List<PetSnapshot>(_pets.Count);
        for (var i = 0; i < _pets.Count; i++)
        {
            var q = _pets[i];
            snaps.Add(new PetSnapshot(i, q._sim.Cx, q._sim.FeetY - q._size / 2.0, q._needs.Current.Hunger,
                Visible: !q._vis.IsHidden && !q._sleeping, Held: q._dragging || q._drag.IsPressed || q._iconHold,
                Asleep: q._sleeping, Tired: false));
        }
        var id = PetPicker.PrankActor(snaps, double.NaN, double.NaN);
        return id is { } k ? _pets[k] : Primary;
    }

    /// <summary>
    /// D-12: the reactions speaker is chosen by PetPicker.Speaker (visible, non-held pet nearest pet 0's position; lowest id on ties,
    /// so pet 0 whenever it can speak). With one pet this is pet 0; when no pet is eligible the roster head is returned and the
    /// closed gates silence it.
    /// </summary>
    private PetInstance SpeakerPet()
    {
        var snaps = new List<PetSnapshot>(_pets.Count);
        for (var i = 0; i < _pets.Count; i++)
        {
            var q = _pets[i];
            snaps.Add(new PetSnapshot(i, q._sim.Cx, q._sim.FeetY - q._size / 2.0, q._needs.Current.Hunger,
                Visible: !q._vis.IsHidden && !q._sleeping, Held: q._dragging || q._drag.IsPressed || q._iconHold,
                Asleep: q._sleeping, Tired: false));
        }
        var id = PetPicker.Speaker(snaps, Primary._sim.Cx, Primary._sim.FeetY - Primary._size / 2.0); // pet 0's position: pet 0 itself when it can speak
        return id is { } k ? _pets[k] : Primary;
    }

    private PxRect? PetMonitorWork()
    {
        var actor = PrankActorPet();
        var anchor = new PxPoint((int)Math.Round(actor._sim.Cx), (int)Math.Round(actor._sim.FeetY - actor._size / 2.0));
        return MonitorLayoutMath.FindMonitorForAnchor(_monitors, anchor)?.WorkArea;
    }

    private PxPoint? PrankPetPoint()
    {
        var actor = PrankActorPet();
        return new PxPoint((int)Math.Round(actor._sim.Cx), (int)Math.Round(actor._sim.FeetY - actor._size / 2.0));
    }

    /// <summary>Starts the startup journal replay. Called once by App AFTER it subscribes to prank notices (never from the constructor).</summary>
    public void StartPranks()
    {
        if (_disposed || _pranksStarted) return;
        _pranksStarted = true;
        try
        {
            _prank.Start();
            PumpPranks();
            ScheduleAll();
        }
        catch (Exception ex) { ReportFailure("prank", ex); }
    }

    /// <summary>Restores any displaced icons or windows now (journal replay). Returns the counts.</summary>
    public RestoreCounts RestoreIcons()
    {
        try { return _prank.RestoreNow(); }
        catch (Exception ex) { ReportFailure("prank", ex); return new RestoreCounts(0, 0); }
    }

    public IDisposable SubscribePrankNotices(Action<PrankNotice> handler) => _prank.Subscribe(handler);

    /// <summary>Drives the coordinator once per tick (normal and hidden). Any failure is an emergency stop with restore.</summary>
    private void PumpPranks()
    {
        if (_disposed || !_pranksStarted) return;
        try
        {
            _prankInfo = _prank.Tick();
            _prankDueAt = _prankInfo.Until is { } u ? _proc.Elapsed + u : null;
            LogPrankWhy();
        }
        catch (Exception ex)
        {
            ReportFailure("prank", ex);
            _prankInfo = new PrankTickInfo(null, false);
            _prankDueAt = null;
            try { _prank.OnPause(); } catch { }
        }
    }

    private readonly PrankWhyLog _prankWhy = new();

    /// <summary>One INFO line per change of a kind's reason (blocked, waiting, could not start, running).</summary>
    private void LogPrankWhy()
    {
        foreach (var k in new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows })
            if (_prankWhy.Next(k, _prank.Explain(k)) is { } line) LocalLog.Default.Write("INFO", line);
    }

    /// <summary>The prank deadline for the single loop slot: null when nothing could ever run (blocked kinds request no wakeups).</summary>
    private TimeSpan? UntilPrankDue()
    {
        if (!_pranksStarted || _prankDueAt is not { } at) return null;
        var left = at - _proc.Elapsed;
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }

    /// <summary>Runs a trigger call; a trigger never throws into its caller.</summary>
    private void PrankTrigger(Action trigger)
    {
        try { trigger(); }
        catch (Exception ex) { ReportFailure("prank", ex); }
    }

    public string PackName => Primary._pack.Name;
    public bool PackIsBuiltIn => Primary._pack.IsBuiltIn;

    /// <summary>D-13/SKIN-03: live skin swap of pet 0, preload-first. On any failure the old pack stays. UI thread only.</summary>
    public bool TrySwapPack(LoadedPack pack, out string? error) => SwapPackFor(Primary, pack, out error);

    /// <summary>The one pack swap (D-05): the same preload-first swap for any pet; only that pet's skin changes.</summary>
    private bool SwapPackFor(PetInstance p, LoadedPack pack, out string? error)
    {
        error = null;
        _traitsStale = true;
        if (_disposed) { error = "The pet is shutting down."; return false; }
        if (pack is null) { error = "No skin selected."; return false; }
        if (p._dragging || p._drag.IsPressed) { error = "Try again after releasing the pet."; return false; }

        FrameCache fresh;
        try
        {
            fresh = new FrameCache(pack);
            fresh.Preload(p._scale);
            if (fresh.FrameCount("idle") < 1) throw new InvalidOperationException("The skin has no idle frames.");
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("ERROR", $"skin swap failed: {ex}");
            error = ex.Message.Length > 200 ? ex.Message[..200] : ex.Message;
            return false;
        }

        if (_pets.Count > 1) fresh.SetByteBudget(FrameBudgetPolicy.PerCacheBytes(_pets.Count)); // D-26: a fresh cache joins the shared cap
        p._pack = pack;
        p._frames = fresh;
        p._bodyWidthPx = p.BodyWidthFor(p._scale, p._size);
        p._sim.SetScale(p._scale, p._size, p._bodyWidthPx);
        p._hasShown = false; // Pitfall 8: next present redraws; facing recomputed on Show
        LocalLog.Default.Write("INFO", $"skin swapped to {pack.Name}");

        if (!ReferenceEquals(p, Primary)) { ScheduleAll(); return true; } // an extra pet presents on its next tick
        if (!Primary._vis.IsHidden && !Primary._sleeping)
        {
            if (Primary._paused || _pause.IsPaused) Primary.Show(Primary.IdleName(), 0, false, Primary.TopLeft);
            else Primary.PresentView();
            RecoverIfInvalid(Primary, animate: false);
            ScheduleAll();
        }
        return true;
    }

    private void ApplyScale(PetInstance p, double scale, int size)
    {
        p._scale = scale;
        p._size = size;
        p._fx.Scale = p._scale;
        p._frames.Preload(p._scale);
        p._bodyWidthPx = p.BodyWidthFor(p._scale, p._size);
        p._sim.SetScale(p._scale, p._size, p._bodyWidthPx);
        RefreshSurfaces();
    }

    /// <summary>D-21: instant recovery (display change) or glide (drop) when the body is not covered by the work areas.</summary>
    private void RecoverIfInvalid(PetInstance p, bool animate)
    {
        if (_world.CoversBody(p._sim.Cx, p._sim.FeetY, p._bodyWidthPx, p._size)) return;
        var (rcx, rfeet) = _world.NearestValidPlacement(p._sim.Cx, p._sim.FeetY, p._bodyWidthPx, p._size);
        if (animate)
        {
            p.StartGlide(p.TopLeft, p.TopLeftOf(rcx, rfeet));
        }
        else
        {
            p._sim.Place(rcx, rfeet);
            p._agent.Reset();
        }
    }

    // ---------------------------------------------------------------- OS events (D-28 to D-31)

    /// <summary>The only subscriber to PetWindow.WorldEventRaised. Never rethrows into native frames (Pitfall 10).</summary>
    private void OnWorldEvent(WorldEvent e)
    {
        if (_disposed) return;
        try
        {
            // A display/DPI/taskbar event while DisplayOff is held proves the display is on (self-heal of a lost DisplayOn).
            if (e is WorldEvent.DisplayChange or WorldEvent.DpiChange or WorldEvent.TaskbarCreated
                && _pause.Mask.HasFlag(PauseReason.DisplayOff))
            {
                var before = _pause.Mask;
                _pause.Exit(PauseReason.DisplayOff);
                OnPauseMaskChanged(before, $"Stuck pause self-healed by {e}");
                if (!_pause.IsPaused)
                {
                    foreach (var q in _pets) { q._clock.Reset(); q._agent.Reset(); }
                }
                // continue below: the normal revalidate for this event
            }
            switch (e)
            {
                case WorldEvent.PowerSuspend: EnterSystemPause(PauseReason.Suspend); break;
                case WorldEvent.SessionLock: EnterSystemPause(PauseReason.Lock); break;
                case WorldEvent.DisplayOff: EnterSystemPause(PauseReason.DisplayOff); break;
                case WorldEvent.PowerResume:
                    ExitSystemPause(PauseReason.Suspend, e);
                    // Another pause reason still holds (so Revalidate will not run): still record the resume grace.
                    if (_pause.IsPaused) PrankTrigger(() => _prank.OnResume());
                    break;
                case WorldEvent.SessionUnlock: ExitSystemPause(PauseReason.Lock, e); break;
                case WorldEvent.DisplayOn: ExitSystemPause(PauseReason.DisplayOff, e); break;
                case WorldEvent.DisplayChange:
                case WorldEvent.DpiChange:
                case WorldEvent.WorkAreaChange:
                case WorldEvent.TaskbarCreated:
                case WorldEvent.WindowsChanged:
                case WorldEvent.ForegroundChanged:
                    RequestRevalidate(e);
                    break;
            }
        }
        catch (Exception ex)
        {
            // Deliberately broad: this runs from a WndProc-originated post and must never take the app down.
            LogOnce("World event handling failed", ex);
        }
    }

    /// <summary>
    /// Logs a mask change (with its reason) and arms/disarms the DisplayOff recovery timer from the RESULTING mask,
    /// never from Enter/Exit return values (a DisplayOff arriving under Lock must still be logged and timer-armed).
    /// </summary>
    private void OnPauseMaskChanged(PauseReason before, string what)
    {
        var mask = _pause.Mask;
        if (mask == before) return;
        ApplyNeedsMode();
        LocalLog.Default.Write("INFO", $"{what} mask={SystemPauseGate.Describe(mask)} was={SystemPauseGate.Describe(before)}");
        var displayOff = mask.HasFlag(PauseReason.DisplayOff);
        if (displayOff && !before.HasFlag(PauseReason.DisplayOff)) _displayOffSince = _proc.Elapsed;
        if (displayOff)
        {
            if (_recoveryTimer is null && !_disposed)
            {
                _recoveryTimer = new DispatcherTimer { Interval = _pauseInterval };
                _recoveryTimer.Tick += (_, _) => OnRecoveryTick();
            }
            if (_recoveryTimer is { IsEnabled: false } t) t.Start();
        }
        else
        {
            _recoveryTimer?.Stop();
        }
    }

    private void OnRecoveryTick()
    {
        if (_disposed) return;
        try
        {
            var before = _pause.Mask;
            var now = _proc.Elapsed;
            var cleared = _pause.ExpireStale(now, _pauseTimeout);
            if (cleared == PauseReason.None) return;
            LocalLog.Default.Write("WARN", $"Stuck pause recovered: {cleared} after {(now - _displayOffSince).TotalMinutes:F1} min");
            OnPauseMaskChanged(before, "System pause exit: DisplayOff (safety timeout)");
            if (!_pause.IsPaused)
            {
                foreach (var q in _pets) { q._clock.Reset(); q._agent.Reset(); }
                RequestRevalidate(WorldEvent.DisplayOn); // schedules the next tick
            }
        }
        catch (Exception ex)
        {
            ReportFailure("Pause recovery failed", ex);
        }
    }

    private void EnterSystemPause(PauseReason reason)
    {
        // D-08: a lock (and a session disconnect, mapped to SessionLock) releases pranks first; idempotent.
        if (reason == PauseReason.Lock) PrankTrigger(() => _prank.OnLock());
        var before = _pause.Mask;
        if (reason == PauseReason.Suspend && !before.HasFlag(PauseReason.Suspend)) SaveNeedsOnly(); // TECH-14
        _pause.Enter(reason, _proc.Elapsed);
        if (_pause.Mask == before) return; // duplicate event: nothing changed
        OnPauseMaskChanged(before, $"System pause enter: {reason}");
        foreach (var q in _pets)
        {
            q._fx.HideAll(silentQuitAbort: true);
            q._hover.Reset();
            q._shakeStart = null;
        }
        AbortIconPlay(release: true);
        // Pitfall 14: release any hold so a stale press cannot survive the pause.
        foreach (var q in _pets)
        {
            if (q._drag.IsPressed || q._dragging)
            {
                q._drag.Up(q._lastCursor);
                q._dragging = false;
                q._expr.NoteHeld(false, TimeSpan.Zero);
                q._swing.Reset();
                q._agent.Release(0, 0, false);
            }
            q._throw.Clear();
        }
        _schedule.Clear();
        ScheduleAll(); // SystemPaused: timer cancelled, nothing is presented
    }

    private void ExitSystemPause(PauseReason reason, WorldEvent e)
    {
        var before = _pause.Mask;
        // SessionUnlock proves the display is on: it exits Lock and DisplayOff together. PowerResume uses ExitResume.
        if (e == WorldEvent.SessionUnlock) _pause.Exit(PauseReason.Lock | PauseReason.DisplayOff);
        else if (reason == PauseReason.Suspend) _pause.ExitResume();
        else _pause.Exit(reason);
        var cleared = before & ~_pause.Mask;
        if (cleared != PauseReason.None)
            OnPauseMaskChanged(before, $"System pause exit: {SystemPauseGate.Describe(cleared)} ({e})");
        if (e == WorldEvent.SessionUnlock)
        {
            _disconnectFallback.Reset(); // 0x8 is the normal unlock; the W-11 fallback is no longer needed
            PrankTrigger(() => _prank.OnUnlock());
        }
        if (_pause.IsPaused) return; // another reason (e.g. Lock) still holds
        foreach (var q in _pets) // dt 0, no catch-up; fresh behaviour selection
        {
            q._clock.Reset();
            q._agent.Reset();
        }
        PollInputAll(_proc.Elapsed); // refresh the away state before the next tick
        RequestRevalidate(e);
    }

    /// <summary>W-11: feeds every WTS code to the pure fallback (monotonic time) and re-plans the single loop slot.</summary>
    private void OnSessionCode(int code)
    {
        if (_disposed) return;
        try
        {
            _disconnectFallback.NoteCode(code, _proc.Elapsed);
            if (_pause.IsPaused) ScheduleAll(); // the 10 min deadline may have just appeared
        }
        catch (Exception ex) { ReportFailure("Session code failed", ex); }
    }

    /// <summary>
    /// W-11: runs from the loop wake while a system pause holds. When the bounded fallback fires, clears ONLY the Lock
    /// pause (never DisplayOff, never a console lock: the fallback is disarmed by 0x7) and forwards the unlock.
    /// </summary>
    private void TickSystemPaused()
    {
        try
        {
            if (_disconnectFallback.ShouldClear(_proc.Elapsed))
            {
                LocalLog.Default.Write("INFO", "session: disconnect lock cleared after 10 min reconnect timeout");
                ExitDisconnectLock();
                return;
            }
            ScheduleAll();
        }
        catch (Exception ex) { ReportFailure("Session fallback failed", ex); }
    }

    /// <summary>Lock-only exit path (the shared exit clears Lock and DisplayOff together; this one must not).</summary>
    private void ExitDisconnectLock()
    {
        var before = _pause.Mask;
        _pause.Exit(PauseReason.Lock);
        var cleared = before & ~_pause.Mask;
        if (cleared != PauseReason.None)
            OnPauseMaskChanged(before, "System pause exit: Lock (disconnect fallback)");
        PrankTrigger(() => _prank.OnUnlock());
        if (_pause.IsPaused) { ScheduleAll(); return; } // e.g. DisplayOff still holds
        foreach (var q in _pets) { q._clock.Reset(); q._agent.Reset(); }
        PollInputAll(_proc.Elapsed);
        RequestRevalidate(WorldEvent.SessionUnlock);
    }

    private void RequestRevalidate(WorldEvent e)
    {
        if (_pause.IsPaused) return;
        if (e is WorldEvent.DisplayChange or WorldEvent.DpiChange or WorldEvent.TaskbarCreated or WorldEvent.PowerResume)
            LocalLog.Default.Write("INFO", $"Revalidate: {e}"); // rare events only; not WorkAreaChange (volume)
        if (!IsWindowReason(e) || IsWindowReason(_lastRevalidateReason)) _lastRevalidateReason = e;
        if (_schedule.Request(e, _proc.Elapsed)) Revalidate(e);
        ScheduleAll(); // the pending second pass shows up as UntilRevalidatePass
    }

    /// <summary>D-29/D-30: refresh monitors, apply D-20 recovery, keep the pet on a valid surface. Never touches topmost.</summary>
    private void Revalidate(WorldEvent reason)
    {
        if (_disposed) return;
        try
        {
            // ICON-02: Explorer restarted -> drop the cached shell and reset backoff; resume -> quiet period.
            if (reason == WorldEvent.TaskbarCreated) { _iconPlay?.OnTaskbarCreated(); PrankTrigger(() => _prank.OnTaskbarCreated()); }
            else if (reason == WorldEvent.PowerResume) { _iconPlay?.OnResume(); PrankTrigger(() => _prank.OnResume()); } // 10 min grace via NoteResume
            RefreshWorld(reason.ToString());
            if (reason is WorldEvent.DisplayChange or WorldEvent.DpiChange or WorldEvent.PowerResume
                or WorldEvent.SessionUnlock or WorldEvent.DisplayOn or WorldEvent.TaskbarCreated)
                _react.NoteSettle(_proc.Elapsed); // D-21: 2 s quiet window so re-shown windows are not openings
            RefreshSurfaces();
            RefreshProps();
            if (AllPetsHidden) return; // hidden: no recovery, no present (recovery runs on show)
            if (!IsWindowReason(reason)) FollowDesktopIfNeeded();
            var tl0 = Primary.TopLeft;
            _tracker?.SetPetBand(new PxRect(tl0.X - 2 * Primary._size, tl0.Y - Primary._size, tl0.X + 3 * Primary._size, tl0.Y + 2 * Primary._size));
            ApplyTrayGate(_proc.Elapsed); // Unfreeze here is covered by this very revalidation
            foreach (var q in _pets) // 11-11b: every pet recovers, rescales and presents on its own
            {
                try { RevalidatePet(q, reason); }
                catch (Exception ex) { ReportFailure("Revalidate failed", ex); }
            }
        }
        catch (Exception ex)
        {
            // WR-01: a failed present must not kill the app.
            ReportFailure("Revalidate failed", ex);
        }
    }

    /// <summary>11-11b: the per-pet half of Revalidate (recovery after a display, DPI or resume change, scale follow, present).</summary>
    private void RevalidatePet(PetInstance p, WorldEvent reason)
    {
        if (p._vis.IsHidden) return; // hidden: no recovery, no present (recovery runs on show)
        // While a drag is in progress the next move re-evaluates the scale with hysteresis (D-14).
        if (p._drag.IsPressed) return;

        if (p._gliding && !_world.CoversBody(p._glideTo.X + p._size / 2.0, p._glideTo.Y + p._size, p._bodyWidthPx, p._size))
            p.EndGlide(); // the glide target vanished with the old layout; recovery below picks a new spot

        if (reason is WorldEvent.DisplayChange or WorldEvent.DpiChange or WorldEvent.PowerResume
            or WorldEvent.SessionUnlock or WorldEvent.DisplayOn)
        {
            var body = new PxPoint((int)Math.Round(p._sim.Cx), (int)Math.Round(p._sim.FeetY - p._size / 2.0));
            var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, body);
            if (mon is not null && ScaleFor(mon.Dpi) != p._scale)
                ApplyScale(p, ScaleFor(mon.Dpi), SizeFor(mon.Dpi)); // no hysteresis here
        }

        if (!p._gliding) RecoverIfInvalid(p, animate: false); // D-20 instant teleport (inside: _agent.Reset())
        if (ReferenceEquals(p, Primary)) SyncRiddenWindow();
        if (!IsWindowReason(reason)) p._clock.Reset();

        if (ReferenceEquals(p, Primary) && reason is WorldEvent.DisplayChange or WorldEvent.DpiChange) SavePosition(); // D-34: no-op unless grounded

        if (ShellProbe.Enabled && ReferenceEquals(p, Primary))
        {
            var qstate = NotificationStateProbe.Read();
            ShellProbe.LogWindowProbe(ShellProbe.FormatWindowProbe(reason.ToString(), WindowSurfaces.IsCloaked(Primary._window.Hwnd),
                _vd?.IsOnCurrentDesktop(Primary._window.Hwnd), WindowSurfaces.ClassifyShell(WindowSurfaces.GetForegroundId()),
                _fsMonitors.Count, Primary._fsGate.IsHidden /* fullscreen-only */, NotificationStateProbe.Format(qstate)));
            if (ShellProbe.NotificationDisagreement(Primary._fsGate.IsHidden, qstate)) // fullscreen-only
                ShellProbe.LogWindowProbe("fullscreen signal disagreement");
        }
        if (ShellProbe.Enabled && ReferenceEquals(p, Primary))
            LocalLog.Default.Write("PROBE", $"pet cx={p._sim.Cx:F1} feetY={p._sim.FeetY:F1} coversBody={_world.CoversBody(p._sim.Cx, p._sim.FeetY, p._bodyWidthPx, p._size)}");

        if (p._gliding) return;
        if (p._paused) p.Show(p.IdleName(), 0, false, p.TopLeft); // D-31: never changes _paused
        else p.PresentView();
    }

    /// <summary>Persists the resting position to state.json (atomic). Only written while grounded (D-34).</summary>
    public void SavePosition()
    {
        if (Primary._sim.State != MotionState.Grounded)
        {
            SaveNeedsOnly(); // Quit calls only SavePosition: the needs must still be written (W8)
            return;
        }
        var p = Primary.TopLeft;
        if (TryWriteState(p))
        {
            _lastSavedPos = p;
            _lastSaveStamp = Stopwatch.GetTimestamp();
            _hasSaved = true;
        }
    }

    /// <summary>Writes the v2 state with the last known position (saved, else loaded, else current top-left).</summary>
    private void SaveNeedsOnly()
    {
        PxPoint pos;
        if (_hasSaved) pos = _lastSavedPos;
        else if (_loadedState is { PetX: { } lx, PetY: { } ly }) pos = new PxPoint(lx, ly);
        else pos = Primary.TopLeft;
        TryWriteState(pos);
    }

    private bool TryWriteState(PxPoint pos)
    {
        try
        {
            Primary._needs.Advance(DateTimeOffset.UtcNow);
            SaveRosterIfNeeded(); // D-23: pets.json first, then state.json (pet 0 stays authoritative there)
            _store.SaveState(BuildState(pos));
            Primary._lastNeedsSaveStamp = Stopwatch.GetTimestamp();
            Primary._needsDirty = false;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // TODO(DIST-04): route to local log; stderr is discarded in WinExe
            Console.Error.WriteLine(ex); // a failed save must never crash the pet
            return false;
        }
    }

    private PetStateFile BuildState(PxPoint pos)
    {
        var n = Primary._needs.Current;
        // Prop coordinates come from the host; the bowl food is owned by the shared BowlFood (W7, D-24), WriteTo never touches it.
        var baseState = _props is null ? _loadedState : _props.WriteTo(_loadedState);
        return UpdateState.Apply(baseState with
        {
            SchemaVersion = NeedsMigration.CurrentSchema,
            PetX = pos.X,
            PetY = pos.Y,
            Hunger = n.Hunger,
            Energy = n.Energy,
            Happiness = n.Happiness,
            NeedsSavedUtc = DateTimeOffset.UtcNow.ToString("o"),
            BowlHasFood = _bowl.HasFood,
            BowlFoodPlacedUtc = _bowl.PlacedUtc?.ToString("o"),
        });
    }

    /// <summary>Time until the next throttled needs save; null while paused/hidden (zero wakeups) or nothing changed.</summary>
    private TimeSpan? NeedsSaveDelay()
    {
        if (!Primary._needsDirty || NeedsNapping || AllPetsHidden) return null;
        var left = s_needsSaveInterval - Stopwatch.GetElapsedTime(Primary._lastNeedsSaveStamp);
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    /// <summary>D-16: one place maps pause/hidden state to the needs mode. Fullscreen-hidden stays Awake.</summary>
    private void ApplyNeedsMode()
    {
        var utc = DateTimeOffset.UtcNow;
        foreach (var p in _pets) // 11-11b: each pet's own pause and away state decides its own mode
        {
            var mode = _pause.Mask.HasFlag(PauseReason.Suspend) ? NeedsMode.Offline
                : p._paused || _pause.IsPaused || p._away.IsAway ? NeedsMode.Napping
                : NeedsMode.Awake;
            p._needs.SetMode(utc, mode);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _prank.Dispose(); } catch { } // stops any prank and restores, before the other disposals
        _disconnectFallback.Reset();
        _injectTimer?.Stop();
        _injectTimer = null;
        _alwaysTimer?.Stop();
        _alwaysTimer = null;
        _recoveryTimer?.Stop();
        _recoveryTimer = null;
        _tracker?.Dispose();
        _tracker = null;
        try { _props?.Dispose(); } catch { }
        _props = null;
        DisposeToys(); // PetController.Toys.cs
        _vd?.Dispose();
        _vd = null;
        try { (_shell as IDisposable)?.Dispose(); } catch { } // stops the shell worker (director/shell cleanup)
        _loop.Dispose();
        try { LogSkippedSounds(closing: true); } catch { }
        try { _sound.Dispose(); } catch { }
        foreach (var p in _pets)
        {
            p._fx.Dispose();
            p._window.Dispose();
        }
    }

    // ---------------------------------------------------------------- dev-only fault injection (plan 03-12)

    private static readonly HashSet<string> s_faultModes = new()
    {
        "tick", "tick-always", "ui-throw", "task-throw", "appdomain-throw", "displayoff", "lock-displayoff-unlock",
    };

    private void StartFaultInjection()
    {
        if (_faultMode.Length == 0 || !s_faultModes.Contains(_faultMode)) return; // unknown: no timer, no line
        LocalLog.Default.Write("INFO", $"Fault injection active: {_faultMode}");
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _injectTimer = timer;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _injectTimer = null;
            if (_disposed) return;
            try { FireInjection(); }
            catch (Exception ex) { ReportFailure("Fault injection failed", ex); }
        };
        timer.Start();
    }

    private void FireInjection()
    {
        switch (_faultMode)
        {
            case "tick":
                _injectTickPending = true;
                Tick(); // consume the flag promptly regardless of idle cadence
                break;
            case "tick-always":
                var always = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                _alwaysTimer = always;
                always.Tick += (_, _) =>
                {
                    if (_disposed) return;
                    try { ReportFailure("Tick failed", new InvalidCastException("injected tick-always")); }
                    catch { }
                };
                always.Start();
                break;
            case "ui-throw":
                Dispatcher.UIThread.Post(new Action(() => throw new InvalidOperationException("injected ui-throw")));
                break;
            case "task-throw":
                _ = Task.Run(new Action(() => throw new InvalidOperationException("injected task-throw")));
                _ = Task.Delay(200).ContinueWith(_ =>
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                });
                break;
            case "displayoff":
                // With DESKTOPPET_PAUSE_TIMEOUT_SECONDS=2 this exercises ExpireStale ("Stuck pause recovered").
                EnterSystemPause(PauseReason.DisplayOff);
                break;
            case "lock-displayoff-unlock":
                // Must log the DisplayOff enter under Lock and end at mask=None WITHOUT "Stuck pause recovered".
                EnterSystemPause(PauseReason.Lock);
                EnterSystemPause(PauseReason.DisplayOff);
                ExitSystemPause(PauseReason.Lock, WorldEvent.SessionUnlock);
                break;
            case "appdomain-throw":
                new Thread(() => throw new InvalidOperationException("injected appdomain-throw")).Start();
                break;
        }
    }
}
