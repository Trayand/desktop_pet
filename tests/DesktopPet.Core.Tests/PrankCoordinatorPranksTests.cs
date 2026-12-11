using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Scheduling, icon, cursor, window and stop-trigger behaviour. Fakes and a fake clock only (D-14/D-16).</summary>
public class PrankCoordinatorPranksTests
{
    private const long Hwnd = 77;
    private static readonly PxRect WinOrig = new(200, 200, 900, 700);

    private static PrankDecision Deny(PrankBlockReason r = PrankBlockReason.ToggleOff) => new(false, r);

    private static Func<PrankKind, PrankDecision> Only(PrankKind k) => x => x == k ? CoordRig.Allow : Deny();

    private static void AddWindow(CoordRig r, long hwnd = Hwnd) =>
        r.Windows.Candidates.Add(new WindowCandidate(hwnd, 5000, WinOrig, "Notepad", CoordRig.Work,
            true, false, false, false, false, true, false, false, false));

    private static void Run(CoordRig r, double seconds, double step = 1)
    {
        for (double t = 0; t < seconds; t += step)
        {
            r.Coord.Tick();
            r.Advance(step);
        }
    }

    private static List<IconSnapshot> Snapshot(CoordRig r) => r.Shell.Icons.ToList();

    /// <summary>Starts, lets the icon warm-up pass and ticks until an icon prank has begun and moved at least one icon.</summary>
    private static void BeginIcons(CoordRig r)
    {
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        r.Advance(601);
        for (var i = 0; i < 10 && (r.Coord.Active != PrankKind.Icons || r.Shell.WriteCount == 0); i++)
        {
            r.Coord.Tick();
            r.Advance(1);
        }

        Assert.Equal(PrankKind.Icons, r.Coord.Active);
        Assert.True(r.Shell.WriteCount > 0);
    }

    private static void BeginWindowMidRun(CoordRig r)
    {
        AddWindow(r);
        r.Evaluate = Only(PrankKind.Windows);
        r.Coord.Start();
        r.Coord.Tick(); // begin
        r.Advance(1);
        r.Coord.Tick(); // first move
        Assert.Equal(PrankKind.Windows, r.Coord.Active);
        Assert.NotEqual(WinOrig, r.Windows.Candidates[0].Rect);
    }

    private static void BeginCursor(CoordRig r)
    {
        r.Evaluate = Only(PrankKind.Cursor);
        r.Coord.Start();
        r.Coord.Tick();
        Assert.True(r.Coord.CursorGrabActive);
    }

    // ---- icon pranks and scheduling ----

    [Fact]
    public void No_icon_prank_within_the_warm_up_after_Start()
    {
        var r = new CoordRig();
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        for (var s = 0; s < 89; s++) // Normal warm-up is 90 s (was a 10 min grace)
        {
            r.Coord.Tick();
            Assert.Null(r.Coord.Active);
            r.Advance(1);
        }

        Assert.Equal(0, r.Shell.WriteCount);
        r.Advance(2);
        r.Coord.Tick();
        Assert.Equal(PrankKind.Icons, r.Coord.Active);
    }

    [Fact]
    public void No_icon_prank_within_the_warm_up_after_Resume()
    {
        var r = new CoordRig();
        r.Coord.Start();
        r.Advance(3600);
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.OnResume();
        for (var s = 0; s < 89; s++) // Normal warm-up is 90 s (was a 10 min grace)
        {
            r.Coord.Tick();
            Assert.Null(r.Coord.Active);
            r.Advance(1);
        }

        r.Advance(2);
        r.Coord.Tick();
        Assert.Equal(PrankKind.Icons, r.Coord.Active);
    }

    [Fact]
    public void Idle_wake_for_an_allowed_icon_kind_is_the_remaining_grace()
    {
        var r = new CoordRig();
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        var info = r.Coord.Tick();
        Assert.Equal(90, info.Until!.Value.TotalSeconds, 1);
        Assert.False(info.NeedsFastTicks);
    }

    [Fact]
    public void Icon_prank_runs_returns_after_two_minutes_and_publishes_nothing()
    {
        var r = new CoordRig();
        var original = Snapshot(r);
        var got = r.Collect();
        BeginIcons(r);
        var sawApplied = false;
        for (var i = 0; i < 400 && r.Coord.Active is not null; i++)
        {
            var info = r.Coord.Tick();
            if (r.Coord.Active is not null && info.Until is { } u && u > TimeSpan.FromSeconds(5))
            {
                sawApplied = true;
                Assert.True(u <= PrankScheduler.ReturnDelay);
            }

            r.Advance(1);
        }

        Assert.True(sawApplied);
        Assert.Null(r.Coord.Active);
        Assert.Equal(original, Snapshot(r));
        Assert.Null(r.Store.Current);
        Assert.Equal(MovePurpose.Restore, r.Shell.LastPurpose);
        Assert.Empty(got);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gate_denial_ends_the_prank_and_restores(bool afterApplied)
    {
        var r = new CoordRig();
        var original = Snapshot(r);
        BeginIcons(r);
        if (afterApplied) { Run(r, 8); Assert.Equal(PrankKind.Icons, r.Coord.Active); }

        r.Evaluate = _ => Deny(PrankBlockReason.FullscreenAnyMonitor);
        r.Coord.Tick();
        Assert.Null(r.Coord.Active);
        Assert.Equal(original, Snapshot(r));
        Assert.Null(r.Store.Current);
    }

    [Theory]
    [InlineData("autoarrange")]
    [InlineData("notready")]
    public void Precondition_abort_leaves_no_journal_and_no_claimed_cooldown(string kind)
    {
        var r = new CoordRig();
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        r.Advance(601);
        if (kind == "autoarrange") r.Shell.AutoArrange = true; else r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Coord.Tick();
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Store.SaveCount);
        Assert.Equal(0, r.Shell.WriteCount);

        r.Shell.AutoArrange = false;
        r.Shell.ReadFailure = ShellFailure.None;
        r.Advance(31); // past the begin retry gap; the scheduler cooldown was never claimed
        r.Coord.Tick();
        Assert.Equal(PrankKind.Icons, r.Coord.Active);
    }

    [Fact]
    public void Verify_failure_after_partial_progress_triggers_immediate_restore()
    {
        var r = new CoordRig();
        var original = Snapshot(r);
        r.Shell.AutoRevertAfterWrites = 1;
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        r.Advance(601);
        for (var i = 0; i < 6; i++) { r.Coord.Tick(); r.Advance(1); }

        Assert.Null(r.Coord.Active);
        Assert.Equal(original, Snapshot(r));
        Assert.Null(r.Store.Current);
        Assert.False(r.Coord.RestorePending);
    }

    [Fact]
    public void Only_one_prank_at_a_time()
    {
        var r = new CoordRig();
        AddWindow(r);
        r.AllowAll();
        r.Coord.Start();
        r.Advance(601);
        r.Coord.Tick();
        Assert.Equal(PrankKind.Icons, r.Coord.Active);
        Assert.False(r.Coord.CursorGrabActive);
        Assert.Equal(0, r.Windows.SetPositionCalls);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        Run(r, 5);
        if (r.Coord.Active == PrankKind.Icons)
        {
            Assert.Equal(0, r.Windows.SetPositionCalls);
            Assert.Equal(0, r.Cursor.SetPosCalls);
        }
    }

    [Fact]
    public void No_prank_starts_while_restore_is_pending()
    {
        var r = new CoordRig();
        r.AllowAll();
        AddWindow(r);
        r.Store.Current = r.MovedIconJournal();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Coord.Start();
        Assert.True(r.Coord.RestorePending);
        for (var i = 0; i < 700; i++) { r.Coord.Tick(); r.Advance(1); Assert.Null(r.Coord.Active); }

        Assert.Equal(0, r.Windows.SetPositionCalls);
        Assert.Equal(0, r.Cursor.SetPosCalls);
    }

    private static PrankContext AllClear() => new(
        HideReason.None, false, false, false, true,
        new PrankEnvironment(Acknowledged: true, ShellQuiet: true, LocalSession: true, UserIdle: TimeSpan.FromSeconds(30),
            ForegroundSafe: true, IconShell: IconShellState.Ready));

    [Fact]
    public void Real_gate_without_acknowledgement_produces_no_effects_in_24_hours()
    {
        // Owner decision 2026-12-11: the verified constants are true, so the per-kind acknowledgement is what keeps
        // the real gate closed here; everything else is clear, toggles forced on. NotAcknowledged may schedule
        // blocked rechecks (only ToggleOff, NotImplemented and KindNotVerified are wake-free), but nothing may run.
        var r = new CoordRig();
        AddWindow(r);
        var noAck = AllClear() with { Env = AllClear().Env with { Acknowledged = false } };
        r.Evaluate = k => PrankGate.Evaluate(k, noAck);
        r.Coord.Start();
        for (var s = 0; s < 24 * 3600; s++)
        {
            r.Coord.Tick();
            r.Advance(1);
        }

        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        Assert.Equal(0, r.Windows.SetPositionCalls);
        Assert.Null(r.Coord.Active);
    }

    [Fact]
    public void Real_gate_with_settings_normalised_without_acknowledgement_requests_no_wakeups_and_no_effects_in_24_hours()
    {
        // Without an ack, settings normalisation forces each toggle off, so the real gate reports ToggleOff:
        // no wakeups (idle CPU) and no effects for 24 hours.
        var norm = Persistence.SettingsMigration.Normalize(
            Persistence.AppSettingsFile.Defaults with { Pranks = new Persistence.PrankSettings(true, true, true) });
        var r = new CoordRig();
        AddWindow(r);
        r.Evaluate = k =>
        {
            var on = k switch { PrankKind.Icons => norm.Pranks!.Icons, PrankKind.Cursor => norm.Pranks!.Cursor, _ => norm.Pranks!.Windows };
            return PrankGate.Evaluate(k, AllClear() with { ToggleOn = on, Env = AllClear().Env with { Acknowledged = false } });
        };
        r.Coord.Start();
        for (var s = 0; s < 24 * 3600; s++)
        {
            var info = r.Coord.Tick();
            if (info.Until is not null) Assert.Fail("no wakeup expected while every toggle is normalised off");
            r.Advance(1);
        }

        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        Assert.Equal(0, r.Windows.SetPositionCalls);
        Assert.Null(r.Coord.Active);
    }

    [Fact]
    public void Toggle_off_for_every_kind_requests_no_wakeups()
    {
        var r = new CoordRig();
        r.Coord.Start();
        Assert.Null(r.Coord.Tick().Until);
    }

    private static List<TimeSpan> Begins(PrankKind kind, double hours, ActivityLevel level)
    {
        var r = new CoordRig();
        AddWindow(r);
        r.Level = level;
        r.Evaluate = Only(kind);
        r.Coord.Start();
        var begins = new List<TimeSpan>();
        PrankKind? prev = null;
        for (var s = 0; s < (int)(hours * 3600); s++)
        {
            r.Coord.Tick();
            var a = r.Coord.Active;
            if (a == kind && prev != kind) begins.Add(r.Clock.Elapsed);
            prev = a;
            r.Advance(1);
        }

        return begins;
    }

    private static void AssertGaps(List<TimeSpan> begins, int minutes, int atLeast)
    {
        Assert.True(begins.Count >= atLeast, $"only {begins.Count} begins");
        for (var i = 1; i < begins.Count; i++)
            Assert.True(begins[i] - begins[i - 1] >= TimeSpan.FromMinutes(minutes), $"gap {i} too short");
    }

    [Fact]
    public void Icon_cadence_normal_is_at_least_8_minutes() => AssertGaps(Begins(PrankKind.Icons, 4, ActivityLevel.Normal), 8, 20);

    [Fact]
    public void Icon_cadence_chaotic_is_at_least_4_minutes() => AssertGaps(Begins(PrankKind.Icons, 4, ActivityLevel.Chaotic), 4, 35);

    [Fact]
    public void Cursor_cadence_normal_and_chaotic()
    {
        AssertGaps(Begins(PrankKind.Cursor, 4, ActivityLevel.Normal), 10, 18);
        AssertGaps(Begins(PrankKind.Cursor, 4, ActivityLevel.Chaotic), 5, 35);
    }

    [Fact]
    public void Window_cadence_normal_and_chaotic()
    {
        AssertGaps(Begins(PrankKind.Windows, 4, ActivityLevel.Normal), 6, 28);
        AssertGaps(Begins(PrankKind.Windows, 4, ActivityLevel.Chaotic), 3, 55);
    }

    [Fact]
    public void An_icon_prank_moves_at_most_two_icons()
    {
        var r = new CoordRig();
        var counts = new List<int>();
        r.Store.OnSave = j => { if (j.Phase == JournalPhase.Planned) counts.Add(j.Icons.Count); };
        r.Level = ActivityLevel.Chaotic;
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        Run(r, 3 * 3600);
        Assert.NotEmpty(counts);
        Assert.All(counts, c => Assert.InRange(c, 1, 2));
    }

    // ---- cursor ----

    [Fact]
    public void Cursor_grab_starts_and_requests_fast_ticks()
    {
        var r = new CoordRig();
        r.Evaluate = Only(PrankKind.Cursor);
        r.Coord.Start();
        var info = r.Coord.Tick();
        Assert.Equal(PrankKind.Cursor, r.Coord.Active);
        Assert.True(r.Coord.CursorGrabActive);
        Assert.True(info.NeedsFastTicks);
        Assert.Equal(0, r.Cursor.SetPosCalls); // the pet goes to the cursor first
        r.Advance(0.033);
        r.Coord.Tick(); // contact: the cursor is in the mouth
        Assert.True(r.Coord.CursorCarrying);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        r.Advance(0.033);
        r.Coord.Tick(); // the pet walks: the cursor goes with its mouth
        Assert.True(r.Cursor.SetPosCalls > 0);
        Assert.Equal(r.Pet.Mouth!.Value.Point, r.Cursor.Position);
    }

    [Fact]
    public void Cursor_prank_with_an_unreachable_cursor_never_starts_or_moves_it()
    {
        var r = new CoordRig();
        r.Pet.Reachable = false;
        r.Evaluate = Only(PrankKind.Cursor);
        r.Coord.Start();
        for (var i = 0; i < 120; i++) { r.Coord.Tick(); r.Advance(1); }
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        Assert.True(r.Pet.ApproachCalls >= 2); // retried after the begin gap, never forced
        Assert.Contains("Unreachable", r.Coord.Explain(PrankKind.Cursor));
    }

    [Fact]
    public void Cursor_prank_approach_cancelled_by_input_leaves_the_cursor_alone()
    {
        var r = new CoordRig();
        r.Pet.ReachInstantly = false;
        r.Pet.MouthPos = new PxPoint(100, 500);
        r.Evaluate = Only(PrankKind.Cursor);
        r.Coord.Start();
        r.Coord.Tick();
        for (var i = 0; i < 10; i++) { r.Advance(0.033); r.Coord.Tick(); }
        Assert.True(r.Coord.CursorGrabActive);
        Assert.False(r.Coord.CursorCarrying);
        r.Cursor.UserMoveTo(600, 600);
        r.Advance(0.033);
        r.Coord.Tick();
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        Assert.Equal((CursorReleaseReason.HardMove, false), r.Pet.Ends.Single());
        r.Advance(1);
        r.Coord.Tick();
        Assert.Contains("went for the cursor, stopped: HardMove", r.Coord.Explain(PrankKind.Cursor));
    }

    [Fact]
    public void Cursor_prank_panic_during_the_approach_tells_the_pet_and_never_moves_the_cursor()
    {
        var r = new CoordRig();
        r.Pet.ReachInstantly = false;
        r.Pet.MouthPos = new PxPoint(100, 500);
        r.Evaluate = Only(PrankKind.Cursor);
        r.Coord.Start();
        r.Coord.Tick();
        r.Coord.OnPanic();
        Assert.False(r.Coord.CursorGrabActive);
        Assert.Equal((CursorReleaseReason.Panic, false), r.Pet.Ends.Single());
        Assert.Equal(0, r.Cursor.SetPosCalls);
    }

    [Fact]
    public void Cursor_grab_ends_on_key_press_with_no_further_sets()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Advance(0.033);
        r.Coord.Tick();
        r.Cursor.PressKey();
        r.Advance(0.033);
        r.Coord.Tick();
        var calls = r.Cursor.SetPosCalls;
        Assert.False(r.Coord.CursorGrabActive);
        Assert.Null(r.Coord.Active);
        r.Advance(0.033);
        r.Coord.Tick();
        Assert.Equal(calls, r.Cursor.SetPosCalls);
    }

    [Fact]
    public void Cursor_grab_ends_on_hard_move()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Cursor.UserMoveTo(1500, 900);
        r.Advance(0.033);
        r.Coord.Tick();
        Assert.False(r.Coord.CursorGrabActive);
    }

    [Fact]
    public void Cursor_grab_ends_on_gate_denial_and_on_two_second_cap()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Evaluate = _ => Deny(PrankBlockReason.UserActive);
        r.Advance(0.033);
        r.Coord.Tick();
        Assert.False(r.Coord.CursorGrabActive);

        var r2 = new CoordRig();
        BeginCursor(r2);
        r2.Advance(0.033);
        r2.Coord.Tick(); // contact: the 2 s cap counts from here
        Assert.True(r2.Coord.CursorCarrying);
        r2.Advance(2.1);
        r2.Coord.Tick();
        Assert.False(r2.Coord.CursorGrabActive);
        Assert.Equal((CursorReleaseReason.Cap, true), r2.Pet.Ends.Single());
    }

    [Fact]
    public void Cursor_begin_refused_claims_no_cooldown()
    {
        var r = new CoordRig();
        r.Cursor.Idle = TimeSpan.FromSeconds(1);
        r.Evaluate = Only(PrankKind.Cursor);
        r.Coord.Start();
        r.Coord.Tick();
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        r.Cursor.Idle = TimeSpan.FromSeconds(30);
        r.Advance(31);
        r.Coord.Tick();
        Assert.Equal(PrankKind.Cursor, r.Coord.Active);
    }

    [Fact]
    public void Cursor_never_starts_with_unsafe_foreground_or_elevated_denial()
    {
        var r = new CoordRig();
        r.Probe.State = ForegroundState.Elevated;
        r.Evaluate = Only(PrankKind.Cursor);
        r.Coord.Start();
        Run(r, 120);
        Assert.Equal(0, r.Cursor.SetPosCalls);

        var r2 = new CoordRig();
        r2.Evaluate = _ => Deny(PrankBlockReason.ForegroundElevated);
        r2.Coord.Start();
        Run(r2, 120);
        Assert.Equal(0, r2.Cursor.SetPosCalls);
    }

    // ---- windows ----

    [Fact]
    public void Window_nudge_runs_and_the_window_returns_to_its_original_rect()
    {
        var r = new CoordRig();
        AddWindow(r);
        r.Evaluate = Only(PrankKind.Windows);
        r.Coord.Start();
        Run(r, 10);
        Assert.Null(r.Coord.Active);
        Assert.True(r.Windows.SetPositionCalls >= 3);
        Assert.Equal(WinOrig, r.Windows.Candidates[0].Rect);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Window_nudge_does_not_start_when_an_icon_journal_exists()
    {
        var r = new CoordRig();
        AddWindow(r);
        r.Evaluate = Only(PrankKind.Windows);
        r.Coord.Start();
        r.Store.Current = r.MovedIconJournal();
        Run(r, 60);
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Windows.SetPositionCalls);
    }

    [Fact]
    public void Window_that_fails_verify_becomes_ineligible_for_the_session()
    {
        var r = new CoordRig();
        AddWindow(r);
        r.Windows.DeniedHwnds.Add(Hwnd);
        r.Evaluate = Only(PrankKind.Windows);
        r.Coord.Start();
        Run(r, 5);
        Assert.Null(r.Coord.Active);
        var calls = r.Windows.SetPositionCalls;
        Assert.Equal(1, calls);
        r.Advance(3 * 3600);
        Run(r, 120);
        Assert.Equal(calls, r.Windows.SetPositionCalls);
    }

    // ---- triggers ----

    [Fact]
    public void Panic_restores_icons_in_the_same_call()
    {
        var r = new CoordRig();
        var original = Snapshot(r);
        BeginIcons(r);
        Assert.NotEqual(original, Snapshot(r));
        r.Coord.OnPanic();
        Assert.Null(r.Coord.Active);
        Assert.Equal(original, Snapshot(r));
        Assert.Null(r.Store.Current);
        Assert.Equal(MovePurpose.Restore, r.Shell.LastPurpose);
    }

    [Fact]
    public void Panic_cancels_and_restores_a_nudge()
    {
        var r = new CoordRig();
        BeginWindowMidRun(r);
        r.Coord.OnPanic();
        Assert.Null(r.Coord.Active);
        Assert.Equal(WinOrig, r.Windows.Candidates[0].Rect);
    }

    [Fact]
    public void Panic_releases_the_cursor_and_is_idempotent()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Coord.OnPanic();
        Assert.False(r.Coord.CursorGrabActive);
        Assert.Null(r.Coord.Active);
        var w = r.Shell.WriteCount;
        var s = r.Cursor.SetPosCalls;
        r.Coord.OnPanic();
        Assert.Equal(w, r.Shell.WriteCount);
        Assert.Equal(s, r.Cursor.SetPosCalls);
    }

    [Fact]
    public void After_panic_nothing_starts_while_the_gate_keeps_denying()
    {
        var r = new CoordRig();
        BeginIcons(r);
        r.Coord.OnPanic();
        r.Evaluate = _ => Deny(PrankBlockReason.PanicLatched);
        var w = r.Shell.WriteCount;
        Run(r, 3600);
        Assert.Null(r.Coord.Active);
        Assert.Equal(w, r.Shell.WriteCount);
    }

    private sealed class ThrowingReader : IDesktopShellReader
    {
        private readonly FakeDesktopShell _inner;
        public bool Throw { get; set; }
        public ThrowingReader(FakeDesktopShell inner) => _inner = inner;
        public ShellReadResult ReadSnapshot() => Throw ? throw new InvalidOperationException("shell gone") : _inner.ReadSnapshot();
        public ShellPositionResult ReadPosition(string nameHash) => Throw ? throw new InvalidOperationException("shell gone") : _inner.ReadPosition(nameHash);
        public void Invalidate() => _inner.Invalidate();
    }

    [Fact]
    public void Panic_with_a_throwing_shell_still_completes_and_keeps_the_journal()
    {
        ThrowingReader? reader = null;
        var r = new CoordRig(wrapReader: s => reader = new ThrowingReader(s));
        BeginIcons(r);
        reader!.Throw = true;
        r.Coord.OnPanic();
        Assert.Null(r.Coord.Active);
        Assert.True(r.Coord.RestorePending);
        Assert.NotNull(r.Store.Current);
    }

    [Fact]
    public void Panic_with_a_throwing_shell_still_releases_cursor_and_restores_window()
    {
        ThrowingReader? reader = null;
        var r = new CoordRig(wrapReader: s => reader = new ThrowingReader(s));
        BeginCursor(r);
        reader!.Throw = true;
        r.Coord.OnPanic();
        Assert.False(r.Coord.CursorGrabActive);

        ThrowingReader? reader2 = null;
        var r2 = new CoordRig(wrapReader: s => reader2 = new ThrowingReader(s));
        BeginWindowMidRun(r2);
        reader2!.Throw = true;
        r2.Coord.OnPanic();
        Assert.Equal(WinOrig, r2.Windows.Candidates[0].Rect);
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("fullscreen")]
    public void Pause_and_fullscreen_restore_icons_and_release_cursor_and_nudge(string trigger)
    {
        void Fire(CoordRig r) { if (trigger == "pause") r.Coord.OnPause(); else r.Coord.OnFullscreenStart(); }

        var r1 = new CoordRig();
        var original = Snapshot(r1);
        BeginIcons(r1);
        Fire(r1);
        Assert.Equal(original, Snapshot(r1));
        Assert.Null(r1.Coord.Active);
        Assert.Equal(MovePurpose.Restore, r1.Shell.LastPurpose);

        var r2 = new CoordRig();
        BeginCursor(r2);
        Fire(r2);
        Assert.False(r2.Coord.CursorGrabActive);

        var r3 = new CoordRig();
        BeginWindowMidRun(r3);
        Fire(r3);
        Assert.Equal(WinOrig, r3.Windows.Candidates[0].Rect);
    }

    [Theory]
    [InlineData("lock")]
    [InlineData("disconnect")]
    public void Lock_defers_the_icon_restore_to_unlock_with_no_shell_write_meanwhile(string trigger)
    {
        var r = new CoordRig();
        var original = Snapshot(r);
        BeginIcons(r);
        var writes = r.Shell.WriteCount;
        if (trigger == "lock") r.Coord.OnLock(); else r.Coord.OnDisconnect();
        Assert.Equal(writes, r.Shell.WriteCount);
        Assert.True(r.Coord.RestorePending);
        Assert.Null(r.Coord.Active);
        Assert.NotNull(r.Store.Current);

        r.AllowAll();
        Run(r, 900);
        Assert.Equal(writes, r.Shell.WriteCount);
        Assert.Equal(0, r.Windows.SetPositionCalls);

        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.OnUnlock();
        Assert.False(r.Coord.RestorePending);
        Assert.Equal(original, Snapshot(r));
        Assert.Equal(MovePurpose.Restore, r.Shell.LastPurpose);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Lock_releases_the_cursor_immediately_and_cancels_a_nudge()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Coord.OnLock();
        Assert.False(r.Coord.CursorGrabActive);

        var r2 = new CoordRig();
        BeginWindowMidRun(r2);
        r2.Coord.OnLock();
        Assert.Equal(WinOrig, r2.Windows.Candidates[0].Rect);
        Assert.Null(r2.Coord.Active);
    }

    [Fact]
    public void Dispose_releases_the_cursor_and_restores_icons()
    {
        var r = new CoordRig();
        var original = Snapshot(r);
        BeginIcons(r);
        r.Coord.Dispose();
        Assert.Equal(original, Snapshot(r));

        var r2 = new CoordRig();
        BeginCursor(r2);
        r2.Coord.Dispose();
        Assert.False(r2.Coord.CursorGrabActive);
    }

    [Fact]
    public void RestoreNow_during_an_icon_prank_puts_icons_back()
    {
        var r = new CoordRig();
        var original = Snapshot(r);
        BeginIcons(r);
        var c = r.Coord.RestoreNow();
        Assert.True(c.Total > 0);
        Assert.Equal(c.Restored, c.Total);
        Assert.Equal(original, Snapshot(r));
        Assert.Null(r.Coord.Active);
    }
}
