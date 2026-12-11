using DesktopPet.Core.Settings;
using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Prank;

public sealed record PrankCoordinatorPorts(
    IDesktopShellReader Reader,
    IDesktopIconWriter Writer,
    IWindowMover Windows,
    ICursorPort Cursor,
    IForegroundProbe Foreground,
    IPrankJournalStore Store,
    IPrankClock Clock,
    Random Rng,
    IPrankPet? Pet = null);

public sealed record PrankCoordinatorInputs(
    Func<PrankKind, PrankDecision> Evaluate,
    Func<ActivityLevel> Activity,
    Func<IReadOnlyList<PxRect>> WorkAreas,
    Func<IReadOnlyList<PxRect>> Occluders,
    Func<PxRect> VirtualScreen,
    Func<string> Layout,
    Func<string> NowUtcText,
    Func<PxPoint?> PetCursorTarget,
    Func<PxRect?> PetMonitorWork,
    Func<int> OwnPid);

/// <summary>How long the caller may sleep before the next Tick (null = no wakeup needed) and whether it must tick at the 33 ms cursor cadence.</summary>
public sealed record PrankTickInfo(TimeSpan? Until, bool NeedsFastTicks);

/// <summary>
/// Orchestrator for pranks (PRANK-02..07). Composes the scheduler, gate delegate, icon runner, window nudge runner,
/// cursor machine and restore coordinator. It owns no timers, threads, settings or logging: time comes from the
/// injected clock, the gate arrives as a delegate (a prank starts only when it says Allowed AND the scheduler says
/// due, and stops on any later denial), and notices carry counts only, never names (D-17). Only ONE prank runs at a
/// time. Every stop path is synchronous and exception-safe so panic/pause/fullscreen/lock restore in the same call.
/// The constructor never touches a port; <see cref="Start"/> runs the startup replay.
/// </summary>
public sealed class PrankCoordinator : IDisposable
{
    /// <summary>Minimum gap between two failed begin attempts of one kind (not a cooldown claim).</summary>
    public static readonly TimeSpan BeginRetryGap = TimeSpan.FromSeconds(30);

    /// <summary>Re-check interval for a kind that is enabled and due but currently blocked.</summary>
    public static readonly TimeSpan BlockedRecheck = TimeSpan.FromSeconds(5);

    private readonly PrankCoordinatorPorts _p;
    private readonly PrankCoordinatorInputs _in;
    private readonly PrankScheduler _scheduler;
    private readonly RestoreCoordinator _restore;
    private readonly WindowNudgeRunner _nudge;
    private readonly CursorGrabMachine _cursor;
    private readonly PrankNoticeQueue _notices = new();
    private readonly HashSet<long> _ineligible = new();
    private readonly TimeSpan[] _nextBegin = new TimeSpan[3];
    private readonly string[] _why = { "", "", "" };
    private readonly string[] _beginFail = { "", "", "" };
    private readonly string[] _last = { "", "", "" };
    private readonly bool?[] _wasOn = new bool?[3]; // null until the first look: kinds on at launch are not "switched on"
    private readonly long[] _untilDueTicks = new long[3];
    private IconPrankRunner _icons;

    private PrankKind? _active;
    private bool _started;
    private bool _locked;
    private bool _restorePending;
    private bool _rejected;
    private bool _rejectedReported;
    private bool _pendingReported;
    private bool _startupNoticeOwed;
    private int _retryCount;
    private TimeSpan _retryAt;
    private bool _disposed;

    public PrankCoordinator(PrankCoordinatorPorts ports, PrankCoordinatorInputs inputs)
    {
        _p = ports;
        _in = inputs;
        _scheduler = new PrankScheduler(ports.Clock, ports.Rng);
        _restore = new RestoreCoordinator(ports.Reader, ports.Writer, ports.Windows, ports.Store);
        _nudge = new WindowNudgeRunner(ports.Windows, ports.Store, ports.Clock);
        _cursor = new CursorGrabMachine(ports.Cursor, ports.Foreground, ports.Clock, ports.Pet);
        _icons = NewIconRunner();
    }

    public PrankKind? Active => _active;
    /// <summary>True from the start of the pet's walk to the cursor until the release (busy; the cursor may not be held yet).</summary>
    public bool CursorGrabActive => _cursor.Active;

    /// <summary>True only while the cursor is in the pet's mouth (the only time it is moved).</summary>
    public bool CursorCarrying => _cursor.Carrying;
    public bool RestorePending => _restorePending;

    public IDisposable Subscribe(Action<PrankNotice> h) => _notices.Subscribe(h);

    /// <summary>
    /// Plain-English reason why a kind is or is not running, as of the last Tick (empty before the first one).
    /// Stable text (no countdowns), so a caller can log it once per change. Never contains names or titles.
    /// </summary>
    public string Explain(PrankKind kind) => _why[(int)kind];

    // ---- startup ----

    public void Start()
    {
        if (_started || _disposed) return;
        _started = true;
        _scheduler.NoteAppStart();
        _startupNoticeOwed = true;
        Replay(startup: true);
    }

    public void OnTaskbarCreated() => RetryNow();

    public void OnResume()
    {
        _scheduler.NoteResume();
        RetryNow();
    }

    public void OnUnlock()
    {
        _locked = false;
        RetryNow();
    }

    private void RetryNow()
    {
        if (!_started || _disposed || _locked || !_restorePending || _active is not null) return;
        Replay(startup: false);
    }

    /// <summary>Replays the journal on disk (leftover or holding). Safety action: no toggles, no gate.</summary>
    private RestoreCounts Replay(bool startup)
    {
        JournalLoad load;
        try { load = _p.Store.Load(_in.VirtualScreen()); }
        catch { return Defer(); }

        switch (load.Status)
        {
            case JournalLoadStatus.Missing:
                _startupNoticeOwed = false;
                MarkClear();
                return new RestoreCounts(0, 0);
            case JournalLoadStatus.Rejected:
                // The file is kept for inspection; never deleted. No new prank may overwrite it.
                _rejected = true;
                _startupNoticeOwed = false;
                _restorePending = false;
                if (!_rejectedReported)
                {
                    _rejectedReported = true;
                    _notices.Publish(new PrankNotice(PrankNoticeKind.JournalRejected, new RestoreCounts(0, 0)));
                }

                return new RestoreCounts(0, 0);
            default:
                if (load.Journal is null) { _startupNoticeOwed = false; MarkClear(); return new RestoreCounts(0, 0); }
                return RunRestore(load.Journal, startup);
        }
    }

    private RestoreCounts RunRestore(PrankJournal journal, bool startup)
    {
        RestoreOutcome outcome;
        try { outcome = _restore.Restore(journal, _in.Layout()); }
        catch { return Defer(); }

        var counts = Map(outcome);
        if (outcome.Complete && !outcome.Pending)
        {
            MarkClear();
            if (_startupNoticeOwed && (outcome.IconsRestored + outcome.WindowsRestored) > 0)
                _notices.Publish(new PrankNotice(PrankNoticeKind.StartupRestored, counts));
            _startupNoticeOwed = false;
            return counts;
        }

        Defer();
        if (startup && !_pendingReported)
        {
            _pendingReported = true;
            _notices.Publish(new PrankNotice(PrankNoticeKind.StartupRestorePending, counts));
        }

        return counts;
    }

    /// <summary>
    /// Single mapping from a restore outcome to the counts shown to the user. Restored = icons + windows restored.
    /// Total adds ONLY entries left alone because the user moved them. Entries that ended for another reason
    /// (gone, closed, refused) and entries still pending are excluded, so Total &gt; Restored always means "left alone
    /// because you moved them".
    /// </summary>
    internal static RestoreCounts Map(RestoreOutcome o)
    {
        var restored = o.IconsRestored + o.WindowsRestored;
        return new RestoreCounts(restored, restored + o.IconsUserMoved + o.WindowsUserMoved);
    }

    private RestoreCounts Defer()
    {
        _restorePending = true;
        var wait = _retryCount < ShellHealth.BackoffSchedule.Length ? ShellHealth.BackoffSchedule[_retryCount] : ShellHealth.BackoffStep;
        if (_retryCount < int.MaxValue) _retryCount++;
        _retryAt = _p.Clock.Elapsed + wait;
        return new RestoreCounts(0, 0);
    }

    private void MarkClear()
    {
        _restorePending = false;
        _retryCount = 0;
    }

    public RestoreCounts RestoreNow()
    {
        if (_disposed) return new RestoreCounts(0, 0);
        try
        {
            if (_active == PrankKind.Windows)
            {
                SafeNudgeCancel();
                _active = null;
            }
            else if (_active == PrankKind.Icons)
            {
                var counts = RestoreActiveIcons();
                if (counts is { } c) return c;
            }
        }
        catch { /* fall through to the journal replay */ }

        return Replay(startup: false);
    }

    // ---- tick ----

    public PrankTickInfo Tick()
    {
        if (!_started || _disposed) return new PrankTickInfo(null, false);
        var now = _p.Clock.Elapsed;

        if (_restorePending && !_locked && _active is null && now >= _retryAt)
            Replay(startup: false);

        var d = new PrankDecision[3];
        foreach (var k in AllKinds) d[(int)k] = Safe(k);
        _scheduler.SetActivity(_in.Activity());
        foreach (var k in AllKinds)
        {
            // A kind that was just switched on gets its own warm-up, so it never fires while Settings is still open.
            var on = d[(int)k].Reason is not (PrankBlockReason.ToggleOff or PrankBlockReason.NotImplemented
                or PrankBlockReason.KindNotVerified or PrankBlockReason.NotAcknowledged);
            if (on && _wasOn[(int)k] == false) _scheduler.NoteEnabled(k);
            _wasOn[(int)k] = on;
        }

        foreach (var k in AllKinds)
        {
            _why[(int)k] = WhyBase(k, d[(int)k], now);
            Volatile.Write(ref _untilDueTicks[(int)k], _scheduler.UntilDue(k).Ticks);
        }

        TimeSpan? until;
        var fast = false;

        if (_active is { } act)
        {
            until = DriveActive(act, d, now);
            fast = _cursor.Active;
        }
        else
        {
            until = null;
            _scheduler.SetActivity(_in.Activity());
            if (!_restorePending && !_rejected)
                TryBegin(d, now);
            until = _active is null ? IdleWake(d, now) : ActiveWake(_active.Value, now);
            fast = _cursor.Active;
        }

        if (_restorePending && !_locked && _active is null)
        {
            var r = _retryAt - _p.Clock.Elapsed;
            if (r < TimeSpan.Zero) r = TimeSpan.Zero;
            until = Min(until, r);
        }

        return new PrankTickInfo(until, fast);
    }

    private static readonly PrankKind[] AllKinds = { PrankKind.Icons, PrankKind.Windows, PrankKind.Cursor };

    private PrankDecision Safe(PrankKind k)
    {
        try { return _in.Evaluate(k); }
        catch { return new PrankDecision(false, PrankBlockReason.NotImplemented); }
    }

    private TimeSpan? DriveActive(PrankKind act, PrankDecision[] d, TimeSpan now)
    {
        var allowed = d[(int)act].Allowed;
        switch (act)
        {
            case PrankKind.Icons:
                if (!allowed) { RestoreActiveIcons(); return IdleWake(d, now); }
                if (_icons.Status == IconRunStatus.Applying) _icons.Step();
                if (_icons.Status == IconRunStatus.Aborted || _icons.ReturnDue())
                {
                    RestoreActiveIcons();
                    return IdleWake(d, now);
                }

                return ActiveWake(act, now);

            case PrankKind.Windows:
                if (!allowed) { SafeNudgeCancel(); _active = null; return IdleWake(d, now); }
                try { _nudge.Step(); } catch { SafeNudgeCancel(); }
                if (_nudge.Status != NudgeRunStatus.Running)
                {
                    FinishNudge();
                    return IdleWake(d, now);
                }

                return ActiveWake(act, now);

            default:
                CursorGrabTick t;
                try { t = _cursor.Tick(allowed); }
                catch { _cursor.Release(CursorReleaseReason.ReadFailed); t = new CursorGrabTick(false, CursorReleaseReason.ReadFailed); }
                if (!t.Active)
                {
                    _active = null;
                    _last[(int)PrankKind.Cursor] = (t.Carried ? "carried the cursor, let go: " : "went for the cursor, stopped: ")
                        + (t.Released?.ToString() ?? "unknown");
                }
                return t.Active ? CursorGrabMachine.TickInterval : IdleWake(d, now);
        }
    }

    private TimeSpan? ActiveWake(PrankKind act, TimeSpan now)
    {
        switch (act)
        {
            case PrankKind.Icons:
                if (_icons.Status == IconRunStatus.Applying) return PrankScheduler.WriteSpacing;
                if (_icons.ReturnDueAt is { } due)
                {
                    var left = due - now;
                    return left < TimeSpan.Zero ? TimeSpan.Zero : left;
                }

                return PrankScheduler.WriteSpacing;
            case PrankKind.Windows:
                return _nudge.UntilNextStep ?? TimeSpan.Zero;
            default:
                return CursorGrabMachine.TickInterval;
        }
    }

    /// <summary>Wake time when nothing runs: only kinds that could ever be allowed schedule wakeups (idle CPU, OVL-05).</summary>
    private TimeSpan? IdleWake(PrankDecision[] d, TimeSpan now)
    {
        if (_restorePending || _rejected) return null;
        TimeSpan? best = null;
        foreach (var k in AllKinds)
        {
            var reason = d[(int)k].Reason;
            if (reason is PrankBlockReason.ToggleOff or PrankBlockReason.NotImplemented or PrankBlockReason.KindNotVerified)
                continue;
            var w = _scheduler.UntilNext(new[] { k }) ?? TimeSpan.Zero;
            if (w == TimeSpan.Zero && !d[(int)k].Allowed) w = BlockedRecheck;
            var gap = _nextBegin[(int)k] - now;
            if (gap > w) w = gap;
            best = Min(best, w);
        }

        return best;
    }

    private void TryBegin(PrankDecision[] d, TimeSpan now)
    {
        foreach (var k in AllKinds)
        {
            if (!d[(int)k].Allowed || !_scheduler.IsDue(k) || now < _nextBegin[(int)k]) continue;
            if (BeginKind(k)) { _why[(int)k] = "running"; return; }
            _why[(int)k] = _beginFail[(int)k];
            _nextBegin[(int)k] = now + BeginRetryGap;
        }
    }

    private bool BeginKind(PrankKind k)
    {
        try
        {
            switch (k)
            {
                case PrankKind.Icons:
                {
                    var abort = _icons.Begin(_in.WorkAreas(), _in.Occluders(), _in.Layout(), _in.NowUtcText());
                    if (abort != IconAbortReason.None)
                    {
                        _beginFail[(int)k] = "could not start: " + abort;
                        return false;
                    }
                    _scheduler.TryClaim(PrankKind.Icons);
                    _active = PrankKind.Icons;
                    return true;
                }
                case PrankKind.Windows:
                {
                    var candidates = _p.Windows.EnumerateCandidates();
                    var pick = WindowEligibility.Pick(candidates, _in.OwnPid(), _ineligible, _p.Rng);
                    if (pick is null)
                    {
                        _beginFail[(int)k] = "could not start: no window it may nudge ("
                            + WindowEligibility.Tally(candidates, _in.OwnPid(), _ineligible) + ")";
                        return false;
                    }

                    var nb = _nudge.Begin(pick, _in.Layout(), _in.NowUtcText(), _ineligible);
                    if (nb != NudgeBeginResult.Started)
                    {
                        _beginFail[(int)k] = "could not start: " + nb;
                        return false;
                    }
                    _scheduler.TryClaim(PrankKind.Windows);
                    _active = PrankKind.Windows;
                    return true;
                }
                default:
                {
                    if (_in.PetCursorTarget() is not { } target || _in.PetMonitorWork() is not { } work)
                    {
                        _beginFail[(int)k] = "could not start: the pet is not on a monitor";
                        return false;
                    }

                    var cs = _cursor.Begin(target, work);
                    if (cs != CursorStartCheck.Ok)
                    {
                        _beginFail[(int)k] = "could not start: " + cs;
                        return false;
                    }
                    _scheduler.TryClaim(PrankKind.Cursor);
                    _active = PrankKind.Cursor;
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            _beginFail[(int)k] = "could not start: " + ex.GetType().Name;
            return false;
        }
    }

    /// <summary>The explanation before this tick's begin attempt (a begin attempt overwrites it).</summary>
    private string WhyBase(PrankKind k, PrankDecision d, TimeSpan now)
    {
        if (_active == k) return "running";
        if (d.Reason == PrankBlockReason.ToggleOff) return "off";
        if (d.Reason == PrankBlockReason.UserActive)
        {
            // Quiet log: "you are using the PC" flips with every pause, so it only counts when it is what holds the
            // prank back. Before the kind is due, the cadence is the reason; after a setting-type block (the gate checks
            // idle first), that block stays the reason until the user is idle long enough to re-check it.
            var prev = _why[(int)k];
            if (prev.StartsWith("blocked: AutoArrangeOn", StringComparison.Ordinal)
                || prev.StartsWith("blocked: AlignToGridOn", StringComparison.Ordinal)
                || prev.StartsWith("blocked: IconsHidden", StringComparison.Ordinal))
                return prev;
            if (!_scheduler.IsDue(k)) return WaitingText(k);
        }

        if (!d.Allowed) return "blocked: " + d.Reason;
        if (_rejected) return "waiting: the restore journal was rejected (kept for inspection)";
        if (_restorePending) return "waiting: a restore is still pending";
        if (_active is { } other) return "waiting: another prank (" + other + ") is running";
        if (now < _nextBegin[(int)k] && _beginFail[(int)k].Length > 0) return _beginFail[(int)k];
        if (!_scheduler.IsDue(k)) return WaitingText(k);
        return "ready";
    }

    private string WaitingText(PrankKind k)
    {
        if (_scheduler.InWarmUp(k)) return "waiting: warm-up after launch, resume or switching on";
        return "waiting: its turn" + (_last[(int)k].Length > 0 ? " (last one " + _last[(int)k] + ")" : "");
    }

    /// <summary>Time until a kind's cadence allows its next prank, as of the last Tick (zero when due; the gate still applies). Safe to read from the UI thread.</summary>
    public TimeSpan UntilDue(PrankKind kind) => TimeSpan.FromTicks(Volatile.Read(ref _untilDueTicks[(int)kind]));

    /// <summary>True while this kind is running a prank, as of the last Tick. Safe to read from the UI thread.</summary>
    public bool IsRunning(PrankKind kind) => _why[(int)kind] == "running";

    // ---- stop paths ----

    public void OnPanic() => StopAll(CursorReleaseReason.Panic, restoreIcons: true);
    public void OnPause() => StopAll(CursorReleaseReason.Paused, restoreIcons: true);
    public void OnFullscreenStart() => StopAll(CursorReleaseReason.Fullscreen, restoreIcons: true);

    public void OnLock()
    {
        _locked = true;
        StopAll(CursorReleaseReason.Locked, restoreIcons: false);
    }

    public void OnDisconnect() => OnLock();

    /// <summary>Idempotent and exception-safe: the cursor is released first, and no step prevents the next one.</summary>
    private void StopAll(CursorReleaseReason reason, bool restoreIcons)
    {
        try { _cursor.Release(reason); } catch { }
        var wasIcons = _active == PrankKind.Icons;

        if (_active == PrankKind.Windows || _nudge.Status == NudgeRunStatus.Running)
        {
            SafeNudgeCancel();
            FinishNudge();
        }

        if (wasIcons)
        {
            if (restoreIcons && !_locked) RestoreActiveIcons();
            else
            {
                // Deferred: the journal on disk is the record; restore happens on unlock or next start.
                _icons = NewIconRunner();
                _active = null;
                _restorePending = true;
                _retryCount = 0;
                _retryAt = _p.Clock.Elapsed;
            }
        }
        else if (restoreIcons && !_locked && _restorePending)
        {
            try { Replay(startup: false); } catch { _restorePending = true; }
        }

        _active = null;
    }

    private void SafeNudgeCancel()
    {
        try { _nudge.Cancel(); } catch { _restorePending = true; }
    }

    private void FinishNudge()
    {
        if (_nudge.Status == NudgeRunStatus.Finished && _nudge.End == NudgeEnd.RestoreFailed)
        {
            // The runner kept a replayable journal.
            Defer();
        }

        _last[(int)PrankKind.Windows] = "nudged a window, ended: " + (_nudge.End?.ToString() ?? "cancelled");
        if (_active == PrankKind.Windows) _active = null;
    }

    /// <summary>Restores the running icon prank's journal now. Returns the counts, or null when nothing was restored.</summary>
    private RestoreCounts? RestoreActiveIcons()
    {
        PrankJournal? journal = _icons.Journal;
        _icons = NewIconRunner();
        _active = null;
        if (journal is null)
        {
            try { return Replay(startup: false); }
            catch { Defer(); return null; }
        }

        try
        {
            var c = RunRestore(journal, startup: false);
            _last[(int)PrankKind.Icons] = "moved icons, put back " + c.Restored + " of " + c.Total
                + (_restorePending ? " (rest pending)" : "");
            return c;
        }
        catch { Defer(); return null; }
    }

    private IconPrankRunner NewIconRunner() =>
        new(_p.Reader, _p.Writer, _p.Store, _scheduler, _p.Clock, _p.Rng);

    public void Dispose()
    {
        if (_disposed) return;
        try { StopAll(CursorReleaseReason.Disposed, restoreIcons: true); } catch { }
        _disposed = true;
    }

    private static TimeSpan? Min(TimeSpan? a, TimeSpan? b) =>
        a is null ? b : b is null ? a : (a < b ? a : b);
}
