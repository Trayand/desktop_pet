using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Fake-only, fake-clock evidence for the five ROADMAP success criteria of Phase 7. Nothing here touches the real
/// desktop, cursor, windows, registry or AppData (D-14/D-16). Each fact name starts with its criterion number.
/// </summary>
public class Phase7SuccessCriteriaTests
{
    private const long Hwnd = 77;
    private static readonly PxRect WinOrig = new(200, 200, 900, 700);

    private static PrankDecision Deny(PrankBlockReason r = PrankBlockReason.ToggleOff) => new(false, r);
    private static Func<PrankKind, PrankDecision> Only(PrankKind k) => x => x == k ? CoordRig.Allow : Deny();

    private static void AddWindow(CoordRig r) =>
        r.Windows.Candidates.Add(new WindowCandidate(Hwnd, 5000, WinOrig, "Notepad", CoordRig.Work,
            true, false, false, false, false, true, false, false, false));

    private static void Run(CoordRig r, double seconds, double step = 1)
    {
        for (double t = 0; t < seconds; t += step)
        {
            r.Coord.Tick();
            r.Advance(step);
        }
    }

    private static List<IconSnapshot> Snap(CoordRig r) => r.Shell.Icons.ToList();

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
        r.Coord.Tick();
        r.Advance(1);
        r.Coord.Tick();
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

    /// <summary>A second coordinator over the same fakes and store: what a restarted app sees after a crash.</summary>
    private static PrankCoordinator Restarted(CoordRig r)
    {
        var ports = new PrankCoordinatorPorts(r.Shell, r.Shell, r.Windows, r.Cursor, r.Probe, r.Store, r.Clock, new Random(99));
        var inputs = new PrankCoordinatorInputs(
            _ => Deny(), () => ActivityLevel.Normal, () => new[] { CoordRig.Work }, () => Array.Empty<PxRect>(),
            () => CoordRig.Work, () => r.LayoutText, () => "2026-11-06T11:00:00Z", () => new PxPoint(900, 600),
            () => CoordRig.Work, () => 4242);
        return new PrankCoordinator(ports, inputs);
    }

    // ================= Criterion 1: pet visits icons, never writes; shell trouble means quiet stand-down =================

    private sealed class DirRig
    {
        public readonly FakePrankClock Clock = new();
        public readonly FakeDesktopShell Shell = new();
        public readonly ShellHealth Health;
        public readonly IconPlayCadence Cadence;
        public readonly IconPlayDirector Director;
        public readonly PetFloor Floor = new(1000, 0, 2000);

        public DirRig()
        {
            Health = new ShellHealth(Clock);
            Cadence = new IconPlayCadence(Clock);
            Director = new IconPlayDirector(Shell, Health, Cadence, Clock, new Random(1));
            Shell.Icons.Add(new IconSnapshot("h1", 500, 900, true));
            Shell.Icons.Add(new IconSnapshot("h2", 900, 900, true));
            Clock.Advance(TimeSpan.FromSeconds(61));
        }

        public IconPlayInputs In(bool arrived = false) =>
            new(true, Floor, null, Array.Empty<PxRect>(), 100, 1.0, arrived, ActivityLevel.Normal);

        public void Advance(double s) => Clock.Advance(TimeSpan.FromSeconds(s));

        public bool TryStartVisit()
        {
            var d = Director.Update(In());
            return d.TargetChanged && Director.VisitActive;
        }
    }

    [Fact]
    public void Criterion1_a_full_visit_leaves_every_icon_where_it_was_and_writes_nothing()
    {
        var r = new DirRig();
        var before = r.Shell.Icons.ToList();
        Assert.True(r.TryStartVisit());
        var released = false;
        for (var i = 0; i < 400 && !released; i++)
        {
            r.Advance(0.1);
            released = r.Director.Update(r.In(arrived: true)).ReleaseToPhysics;
        }

        Assert.True(released);
        Assert.False(r.Director.VisitActive);
        Assert.Equal(before, r.Shell.Icons);
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Criterion1_hidden_icons_stand_down_quietly_and_visiting_resumes_when_shown()
    {
        var r = new DirRig();
        r.Shell.IconsHidden = true;
        var ex = Record.Exception(() => r.Director.Update(r.In()));
        Assert.Null(ex);
        Assert.False(r.Director.VisitActive);

        r.Shell.IconsHidden = false;
        r.Advance(61);
        Assert.True(r.TryStartVisit());
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Criterion1_not_ready_shell_stands_down_then_resumes_after_TaskbarCreated()
    {
        var r = new DirRig();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        Assert.Null(Record.Exception(() => r.Director.Update(r.In())));
        Assert.False(r.Director.VisitActive);

        r.Shell.ReadFailure = ShellFailure.None;
        r.Director.OnTaskbarCreated();
        r.Advance(11);
        Assert.True(r.TryStartVisit());
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Criterion1_dead_object_after_an_Explorer_restart_invalidates_and_recovers()
    {
        var r = new DirRig();
        r.Shell.ReadFailure = ShellFailure.DeadObject;
        Assert.Null(Record.Exception(() => r.Director.Update(r.In())));
        Assert.True(r.Shell.InvalidateCount >= 1);
        Assert.False(r.Director.VisitActive);

        r.Shell.ReadFailure = ShellFailure.None;
        r.Director.OnTaskbarCreated();
        r.Advance(11);
        Assert.True(r.TryStartVisit());
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Criterion1_an_abandoned_worker_twice_turns_icon_play_off_for_good_without_error()
    {
        var r = new DirRig();
        r.Shell.ReadFailure = ShellFailure.Abandoned;
        Assert.Null(Record.Exception(() => r.Director.Update(r.In())));
        r.Advance(11);
        Assert.Null(Record.Exception(() => r.Director.Update(r.In())));
        Assert.Equal(ShellHealthState.DisabledUntilRestart, r.Health.State);
        Assert.Null(r.Director.UntilNext());

        r.Shell.ReadFailure = ShellFailure.None;
        r.Director.OnTaskbarCreated();
        var reads = r.Shell.ReadCount;
        for (var i = 0; i < 50; i++)
        {
            r.Advance(30);
            r.Director.Update(r.In());
        }

        Assert.Equal(reads, r.Shell.ReadCount);
        Assert.False(r.Director.VisitActive);
        Assert.Equal(0, r.Shell.WriteCount);
    }

    // ================= Criterion 2: icon prank is bounded, journaled and exactly reversible =================

    [Fact]
    public void Criterion2_an_icon_prank_moves_at_most_two_icons()
    {
        var r = new CoordRig();
        var original = Snap(r);
        var planned = new List<int>();
        var maxChanged = 0;
        r.Store.OnSave = j => { if (j.Phase == JournalPhase.Planned) planned.Add(j.Icons.Count); };
        r.Level = ActivityLevel.Chaotic;
        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        for (var s = 0; s < 3 * 3600; s++)
        {
            r.Coord.Tick();
            var changed = r.Shell.Icons.Where((x, i) => x != original[i]).Count();
            maxChanged = Math.Max(maxChanged, changed);
            r.Advance(1);
        }

        Assert.NotEmpty(planned);
        Assert.All(planned, c => Assert.InRange(c, 1, 2));
        Assert.InRange(maxChanged, 1, 2);
    }

    [Fact]
    public void Criterion2_after_a_simulated_crash_a_fresh_coordinator_restores_every_icon_exactly()
    {
        var r = new CoordRig();
        var original = Snap(r);
        BeginIcons(r);
        Assert.NotEqual(original, Snap(r));
        Assert.NotNull(r.Store.Current);

        // The old coordinator is simply abandoned (process killed); only the journal and the desktop survive.
        using var next = Restarted(r);
        var got = new List<PrankNotice>();
        next.Subscribe(got.Add);
        next.Start();

        Assert.Equal(original, Snap(r));
        Assert.Null(r.Store.Current);
        Assert.False(next.RestorePending);
        Assert.Equal(MovePurpose.Restore, r.Shell.LastPurpose);
        Assert.Equal(PrankNoticeKind.StartupRestored, Assert.Single(got).Kind);
    }

    [Fact]
    public void Criterion2_Restore_my_icons_restores_exactly_and_reports_counts()
    {
        var r = new CoordRig();
        var original = Snap(r);
        BeginIcons(r);
        var counts = r.Coord.RestoreNow();
        Assert.True(counts.Total > 0);
        Assert.Equal(counts.Total, counts.Restored);
        Assert.Equal(original, Snap(r));
        Assert.Null(r.Coord.Active);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Criterion2_an_icon_the_user_moved_is_left_alone_and_counted_as_not_restored()
    {
        var r = new CoordRig();
        var original = Snap(r);
        BeginIcons(r);
        var movedIndex = Enumerable.Range(0, original.Count).First(i => r.Shell.Icons[i] != original[i]);
        var theirs = r.Shell.Icons[movedIndex] with { X = r.Shell.Icons[movedIndex].X + 40, Y = r.Shell.Icons[movedIndex].Y + 40 };
        r.Shell.Icons[movedIndex] = theirs;

        var counts = r.Coord.RestoreNow();
        Assert.True(counts.Restored < counts.Total);
        Assert.Equal(theirs, r.Shell.Icons[movedIndex]);
    }

    [Theory]
    [InlineData("autoarrange")]
    [InlineData("grid-unknown")]
    [InlineData("grid-on")]
    public void Criterion2_Auto_arrange_or_Align_to_grid_on_or_unknown_refuses_the_prank_with_zero_writes(string mode)
    {
        var r = new CoordRig();
        switch (mode)
        {
            case "autoarrange": r.Shell.AutoArrange = true; break;
            case "grid-unknown": r.Shell.SnapToGrid = null; break;
            default: r.Shell.SnapToGrid = true; break;
        }

        r.Evaluate = Only(PrankKind.Icons);
        r.Coord.Start();
        r.Advance(601);
        Run(r, 120);
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Equal(0, r.Store.SaveCount);
    }

    // ================= Criterion 3: cursor grab is short, interruptible and silent afterwards =================

    private static void AssertCursorSilentAfterEnd(CoordRig r)
    {
        Assert.False(r.Coord.CursorGrabActive);
        Assert.Null(r.Coord.Active);
        var calls = r.Cursor.SetPosCalls;
        for (var i = 0; i < 20; i++)
        {
            r.Advance(0.033);
            r.Coord.Tick();
        }

        Assert.Equal(calls, r.Cursor.SetPosCalls);
    }

    [Fact]
    public void Criterion3_the_grab_ends_at_the_two_second_cap_and_stops_pulling()
    {
        var r = new CoordRig();
        BeginCursor(r);
        var start = r.Clock.Elapsed;
        var ticks = 0;
        while (r.Coord.CursorGrabActive && ticks++ < 200)
        {
            r.Advance(0.033);
            r.Coord.Tick();
        }

        Assert.False(r.Coord.CursorGrabActive);
        var took = (r.Clock.Elapsed - start).TotalSeconds;
        Assert.InRange(took, 1.9, 3.0);
        AssertCursorSilentAfterEnd(r);
    }

    [Fact]
    public void Criterion3_a_16_px_hard_move_by_the_user_ends_the_grab()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Advance(0.033);
        r.Coord.Tick();
        var p = r.Cursor.Position;
        r.Cursor.Position = new PxPoint(p.X + 16, p.Y);
        r.Advance(0.033);
        r.Coord.Tick();
        AssertCursorSilentAfterEnd(r);
    }

    [Fact]
    public void Criterion3_any_key_ends_the_grab()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Advance(0.033);
        r.Coord.Tick();
        r.Cursor.PressKey();
        r.Advance(0.033);
        r.Coord.Tick();
        AssertCursorSilentAfterEnd(r);
    }

    [Fact]
    public void Criterion3_the_panic_call_ends_the_grab_at_once()
    {
        var r = new CoordRig();
        BeginCursor(r);
        r.Advance(0.033);
        r.Coord.Tick();
        r.Coord.OnPanic();
        AssertCursorSilentAfterEnd(r);
    }

    // ================= Criterion 4: a window nudge always ends on the exact original rect =================

    [Fact]
    public void Criterion4_the_nudge_returns_the_window_to_its_exact_original_rect()
    {
        var r = new CoordRig();
        AddWindow(r);
        r.Evaluate = Only(PrankKind.Windows);
        r.Coord.Start();
        Run(r, 10);
        Assert.Null(r.Coord.Active);
        Assert.True(r.Windows.SetPositionCalls >= 3);
        Assert.True(r.Windows.TryGetRect(Hwnd, out var rect));
        Assert.Equal(WinOrig, rect);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Criterion4_cancel_in_the_middle_still_ends_on_the_exact_original_rect()
    {
        var r = new CoordRig();
        BeginWindowMidRun(r);
        r.Coord.RestoreNow();
        Assert.Null(r.Coord.Active);
        Assert.Equal(WinOrig, r.Windows.Candidates[0].Rect);

        var r2 = new CoordRig();
        BeginWindowMidRun(r2);
        r2.Coord.OnPanic();
        Assert.Equal(WinOrig, r2.Windows.Candidates[0].Rect);
    }

    [Fact]
    public void Criterion4_a_window_the_user_dragged_is_left_where_the_user_put_it()
    {
        var r = new CoordRig();
        BeginWindowMidRun(r);
        r.Windows.ExternalMove(Hwnd, 321, 123);
        var theirs = r.Windows.Candidates[0].Rect;
        Run(r, 10);
        Assert.Null(r.Coord.Active);
        Assert.Equal(theirs, r.Windows.Candidates[0].Rect);

        var r2 = new CoordRig();
        BeginWindowMidRun(r2);
        r2.Windows.ExternalMove(Hwnd, 321, 123);
        var theirs2 = r2.Windows.Candidates[0].Rect;
        r2.Coord.OnPanic();
        Assert.Equal(theirs2, r2.Windows.Candidates[0].Rect);
    }

    // ================= Criterion 5: environment safety =================

    private static PrankContext Clear() => new(
        HideReason.None, false, false, false, true,
        new PrankEnvironment(Acknowledged: true, ShellQuiet: true, LocalSession: true, UserIdle: TimeSpan.FromSeconds(30),
            ForegroundSafe: true, IconShell: IconShellState.Ready));

    private static PrankContext Variant(string name, PrankContext c) => name switch
    {
        "fullscreen" => c with { AnyMonitorFullscreen = true },
        "locked" => c with { SessionLocked = true },
        "busy-shell" => c with { Env = c.Env with { ShellQuiet = false } },
        "remote" => c with { Env = c.Env with { LocalSession = false } },
        "elevated" => c with { Env = c.Env with { ForegroundSafe = false } },
        "hidden" => c with { Hidden = HideReason.UserHide },
        "panic" => c with { Hidden = HideReason.Panic },
        "paused" => c with { Paused = true },
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static PrankBlockReason Expected(string name) => name switch
    {
        "fullscreen" => PrankBlockReason.FullscreenAnyMonitor,
        "locked" => PrankBlockReason.SessionLocked,
        "busy-shell" => PrankBlockReason.ShellBusy,
        "remote" => PrankBlockReason.RemoteSession,
        "elevated" => PrankBlockReason.ForegroundElevated,
        "hidden" => PrankBlockReason.PetHidden,
        "panic" => PrankBlockReason.PanicLatched,
        _ => PrankBlockReason.Paused,
    };

    public static IEnumerable<object[]> GateCases()
    {
        foreach (var v in new[] { "fullscreen", "locked", "busy-shell", "remote", "hidden", "panic", "paused" })
            foreach (var k in new[] { PrankKind.Icons, PrankKind.Windows, PrankKind.Cursor })
                yield return new object[] { v, k };
        yield return new object[] { "elevated", PrankKind.Windows };
        yield return new object[] { "elevated", PrankKind.Cursor };
    }

    [Theory]
    [MemberData(nameof(GateCases))]
    public void Criterion5_a_blocking_condition_denies_with_its_reason_and_nothing_starts(string variant, PrankKind kind)
    {
        var ctx = Variant(variant, Clear());
        Assert.Equal(new PrankDecision(true, PrankBlockReason.Allowed), PrankGate.Evaluate(true, true, kind, Clear()));
        var d = PrankGate.Evaluate(true, true, kind, ctx);
        Assert.False(d.Allowed);
        Assert.Equal(Expected(variant), d.Reason);

        var r = new CoordRig();
        AddWindow(r);
        r.Evaluate = k => k == kind ? PrankGate.Evaluate(true, true, k, ctx) : Deny();
        r.Coord.Start();
        r.Advance(601);
        Run(r, 600);
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Equal(0, r.Windows.SetPositionCalls);
        Assert.Equal(0, r.Cursor.SetPosCalls);
    }

    [Theory]
    [MemberData(nameof(GateCases))]
    public void Criterion5_a_blocking_condition_stops_a_running_prank_and_puts_everything_back(string variant, PrankKind kind)
    {
        var ctx = Clear();
        var r = new CoordRig();
        var iconsBefore = Snap(r);
        AddWindow(r);
        r.Evaluate = k => k == kind ? PrankGate.Evaluate(true, true, k, ctx) : Deny();
        r.Coord.Start();
        r.Advance(601);
        for (var i = 0; i < 10 && r.Coord.Active != kind; i++)
        {
            r.Coord.Tick();
            r.Advance(1);
        }

        Assert.Equal(kind, r.Coord.Active);
        if (kind == PrankKind.Icons)
        {
            for (var i = 0; i < 10 && r.Shell.WriteCount == 0; i++) { r.Coord.Tick(); r.Advance(1); }
            Assert.True(r.Shell.WriteCount > 0);
        }
        else if (kind == PrankKind.Windows)
        {
            r.Coord.Tick();
            r.Advance(1);
            r.Coord.Tick();
        }

        ctx = Variant(variant, ctx);
        r.Coord.Tick();

        Assert.Null(r.Coord.Active);
        Assert.False(r.Coord.CursorGrabActive);
        Assert.Equal(iconsBefore, Snap(r));
        Assert.Equal(WinOrig, r.Windows.Candidates[0].Rect);
        var w = r.Shell.WriteCount;
        var s = r.Cursor.SetPosCalls;
        var p = r.Windows.SetPositionCalls;
        Run(r, 120);
        Assert.Equal(w, r.Shell.WriteCount);
        Assert.Equal(s, r.Cursor.SetPosCalls);
        Assert.Equal(p, r.Windows.SetPositionCalls);
    }

    [Fact]
    public void Criterion5_a_disconnected_session_stops_every_running_prank_and_defers_icon_restore_until_unlock()
    {
        var rc = new CoordRig();
        BeginCursor(rc);
        rc.Coord.OnDisconnect();
        Assert.False(rc.Coord.CursorGrabActive);

        var rw = new CoordRig();
        BeginWindowMidRun(rw);
        rw.Coord.OnDisconnect();
        Assert.Equal(WinOrig, rw.Windows.Candidates[0].Rect);

        var r = new CoordRig();
        var original = Snap(r);
        BeginIcons(r);
        var writes = r.Shell.WriteCount;
        r.Coord.OnDisconnect();
        Assert.Null(r.Coord.Active);
        Assert.Equal(writes, r.Shell.WriteCount);
        r.Evaluate = Only(PrankKind.Icons);
        Run(r, 900);
        Assert.Equal(writes, r.Shell.WriteCount);
        r.Coord.OnUnlock();
        Assert.Equal(original, Snap(r));
    }

    [Fact]
    public void Criterion5_a_fullscreen_window_on_any_monitor_stops_a_running_prank_through_the_start_call()
    {
        var r = new CoordRig();
        var original = Snap(r);
        BeginIcons(r);
        r.Coord.OnFullscreenStart();
        Assert.Null(r.Coord.Active);
        Assert.Equal(original, Snap(r));
    }

    // Owner decision 2026-12-11: the verified constants are true, so the stored per-kind acknowledgement (given only
    // through the consent dialog) is what a hand-edited file without it cannot get past.
    private static AppSettingsFile HandEdited() => AppSettingsFile.Defaults with
    {
        Pranks = new PrankSettings(true, true, true),
    };

    [Fact]
    public void Criterion5_with_the_shipped_verified_constants_a_hand_edited_settings_file_without_consent_produces_zero_effects_for_24_hours()
    {
        var norm = SettingsMigration.Normalize(HandEdited());
        Assert.False(norm.Pranks!.Icons);
        Assert.False(norm.Pranks.Cursor);
        Assert.False(norm.Pranks.Windows);

        var r = new CoordRig();
        AddWindow(r);
        var original = Snap(r);
        // The REAL gate (shipped constants), every other condition clear, the toggles and acknowledgements as
        // normalised from the edited file.
        r.Evaluate = k =>
        {
            var on = k switch { PrankKind.Icons => norm.Pranks.Icons, PrankKind.Cursor => norm.Pranks.Cursor, _ => norm.Pranks.Windows };
            var ack = k switch { PrankKind.Icons => norm.Pranks.IconsAck, PrankKind.Cursor => norm.Pranks.CursorAck, _ => norm.Pranks.WindowsAck };
            return PrankGate.Evaluate(k, Clear() with { ToggleOn = on, Env = Clear().Env with { Acknowledged = ack } });
        };
        r.Level = ActivityLevel.Chaotic;
        r.Coord.Start();
        for (var s = 0; s < 24 * 3600; s++)
        {
            r.Coord.Tick();
            r.Advance(1);
        }

        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Equal(0, r.Cursor.SetPosCalls);
        Assert.Equal(0, r.Windows.SetPositionCalls);
        Assert.Equal(original, Snap(r));
        Assert.Equal(WinOrig, r.Windows.Candidates[0].Rect);
    }

    [Fact]
    public void Criterion5_even_with_every_toggle_forced_on_the_real_gate_denies_every_kind_without_acknowledgement()
    {
        // Owner decision 2026-12-11: verified constants are true; the acknowledgement still gates every kind.
        foreach (var k in new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows })
        {
            var d = PrankGate.Evaluate(k, Clear() with { Env = Clear().Env with { Acknowledged = false } });
            Assert.False(d.Allowed);
            Assert.Equal(PrankBlockReason.NotAcknowledged, d.Reason);
        }
    }
}
