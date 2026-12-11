using DesktopPet.Core.Prank;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 2026-12-11 owner report: "turned every prank on in Settings, used the pet for over 10 minutes, nothing happened".
/// These pin the fixed behaviour: a kind switched on waits a short warm-up (never fires while Settings is still in
/// front), then fires within about 1 to 3 minutes once the user leaves the PC alone; two kinds never fire back to
/// back; and the coordinator says in plain text why a kind is waiting, so the log can explain a quiet pet.
/// </summary>
public class PrankFirstPrankTests
{
    private static readonly PxRect WinOrig = new(200, 200, 900, 700);
    private static PrankDecision Deny(PrankBlockReason r) => new(false, r);

    private static void AddWindow(CoordRig r, PxRect? rect = null, bool maximized = false) =>
        r.Windows.Candidates.Add(new WindowCandidate(77, 5000, rect ?? WinOrig, "Notepad", CoordRig.Work,
            true, false, maximized, false, false, true, false, false, false));

    /// <summary>Seconds from switching every kind on (user idle all along) to the first prank of any kind.</summary>
    private static double FirstPrankAfterSwitchingOn(ActivityLevel level)
    {
        var r = new CoordRig { Level = level };
        AddWindow(r);
        r.Coord.Start();
        for (var s = 0; s < 600; s++) { r.Coord.Tick(); r.Advance(1); } // pranks off for 10 minutes
        r.AllowAll(); // switched on in Settings (and the user is idle from now on)
        for (var s = 0; s < 3600; s++)
        {
            r.Coord.Tick();
            if (r.Coord.Active is not null) return s;
            r.Advance(1);
        }

        return double.PositiveInfinity;
    }

    [Theory]
    [InlineData(ActivityLevel.Chaotic, 45)]
    [InlineData(ActivityLevel.Normal, 90)]
    [InlineData(ActivityLevel.Calm, 180)]
    public void Switching_on_fires_the_first_prank_after_the_warm_up_and_within_three_minutes(ActivityLevel level, int warmUp)
    {
        var t = FirstPrankAfterSwitchingOn(level);
        Assert.InRange(t, warmUp, warmUp + 2);
        Assert.True(t <= 180);
    }

    [Fact]
    public void A_kind_switched_on_never_fires_at_once_while_settings_is_in_front()
    {
        var r = new CoordRig();
        AddWindow(r);
        r.Coord.Start();
        r.Coord.Tick();
        r.Advance(1);
        r.Evaluate = k => k == PrankKind.Windows ? CoordRig.Allow : Deny(PrankBlockReason.ToggleOff);
        for (var s = 0; s < 89; s++)
        {
            r.Coord.Tick();
            Assert.Null(r.Coord.Active);
            r.Advance(1);
        }

        Assert.Equal(0, r.Windows.SetPositionCalls);
        Assert.StartsWith("waiting: warm-up", r.Coord.Explain(PrankKind.Windows));
    }

    [Fact]
    public void Kinds_already_on_at_launch_need_no_warm_up_for_cursor_and_windows()
    {
        var r = new CoordRig();
        r.Evaluate = k => k == PrankKind.Cursor ? CoordRig.Allow : Deny(PrankBlockReason.ToggleOff);
        r.Coord.Start();
        r.Coord.Tick();
        Assert.True(r.Coord.CursorGrabActive);
    }

    [Fact]
    public void Two_kinds_never_fire_back_to_back()
    {
        var r = new CoordRig();
        AddWindow(r);
        r.AllowAll();
        r.Coord.Start();
        var begins = new List<(PrankKind Kind, TimeSpan At)>();
        PrankKind? prev = null;
        for (var s = 0; s < 2 * 3600; s++)
        {
            r.Coord.Tick();
            if (r.Coord.Active is { } a && a != prev) begins.Add((a, r.Clock.Elapsed));
            prev = r.Coord.Active;
            r.Advance(1);
        }

        Assert.True(begins.Count >= 10, $"only {begins.Count} pranks in two idle hours");
        for (var i = 1; i < begins.Count; i++)
            Assert.True(begins[i].At - begins[i - 1].At >= PrankScheduler.Breather(ActivityLevel.Normal), $"gap {i} too short");
        Assert.Contains(begins, b => b.Kind == PrankKind.Icons);
        Assert.Contains(begins, b => b.Kind == PrankKind.Cursor);
        Assert.Contains(begins, b => b.Kind == PrankKind.Windows);
    }

    [Fact]
    public void Explain_names_the_gate_reason_while_blocked()
    {
        var r = new CoordRig();
        r.Evaluate = k => k == PrankKind.Icons ? Deny(PrankBlockReason.AlignToGridOn) : Deny(PrankBlockReason.UserActive);
        r.Coord.Start();
        Assert.Equal("", r.Coord.Explain(PrankKind.Icons)); // nothing before the first tick
        r.Coord.Tick();
        Assert.Equal("blocked: AlignToGridOn", r.Coord.Explain(PrankKind.Icons));
        Assert.Equal("blocked: UserActive", r.Coord.Explain(PrankKind.Cursor));
        Assert.Equal("blocked: UserActive", r.Coord.Explain(PrankKind.Windows));
    }

    [Fact]
    public void Explain_says_off_for_a_toggled_off_kind_and_running_while_it_runs()
    {
        var r = new CoordRig();
        r.Evaluate = k => k == PrankKind.Cursor ? CoordRig.Allow : Deny(PrankBlockReason.ToggleOff);
        r.Coord.Start();
        r.Coord.Tick();
        Assert.Equal("off", r.Coord.Explain(PrankKind.Icons));
        Assert.Equal("running", r.Coord.Explain(PrankKind.Cursor));
        Assert.True(r.Coord.IsRunning(PrankKind.Cursor));
        for (var i = 0; i < 100 && r.Coord.CursorGrabActive; i++) { r.Advance(0.033); r.Coord.Tick(); }
        r.Advance(1);
        r.Coord.Tick();
        Assert.False(r.Coord.IsRunning(PrankKind.Cursor));
        Assert.StartsWith("waiting: its turn (last one pulled the cursor, released: ", r.Coord.Explain(PrankKind.Cursor));
        Assert.True(r.Coord.UntilDue(PrankKind.Cursor) > TimeSpan.Zero);
    }

    [Fact]
    public void Explain_says_why_a_window_prank_could_not_start()
    {
        var r = new CoordRig();
        AddWindow(r, maximized: true);
        r.Evaluate = k => k == PrankKind.Windows ? CoordRig.Allow : Deny(PrankBlockReason.ToggleOff);
        r.Coord.Start();
        r.Coord.Tick();
        Assert.Null(r.Coord.Active);
        Assert.Equal("could not start: no window it may nudge (Maximized x1)", r.Coord.Explain(PrankKind.Windows));
        r.Advance(1);
        r.Coord.Tick(); // inside the begin retry gap the reason stays the same (one log line, not one per tick)
        Assert.Equal("could not start: no window it may nudge (Maximized x1)", r.Coord.Explain(PrankKind.Windows));
    }

    [Fact]
    public void Explain_says_why_a_cursor_prank_could_not_start()
    {
        var r = new CoordRig();
        r.Cursor.Position = new PxPoint(5000, 500); // the cursor is on another monitor
        r.Evaluate = k => k == PrankKind.Cursor ? CoordRig.Allow : Deny(PrankBlockReason.ToggleOff);
        r.Coord.Start();
        r.Coord.Tick();
        Assert.False(r.Coord.CursorGrabActive);
        Assert.Equal("could not start: CursorOffMonitor", r.Coord.Explain(PrankKind.Cursor));
    }

    [Fact]
    public void Window_tally_counts_refusal_reasons_without_titles()
    {
        var w = new WindowCandidate(1, 5, WinOrig, "Notepad", CoordRig.Work, true, false, false, false, false, true, false, false, false);
        var list = new[] { w with { Maximized = true }, w with { Hwnd = 2, Maximized = true }, w with { Hwnd = 3, Minimized = true } };
        Assert.Equal("Maximized x2, Minimized x1", WindowEligibility.Tally(list, 99, new HashSet<long>()));
        Assert.Equal("no windows", WindowEligibility.Tally(Array.Empty<WindowCandidate>(), 99, new HashSet<long>()));
        Assert.DoesNotContain("Notepad", WindowEligibility.Tally(list, 99, new HashSet<long>()));
    }

    [Fact]
    public void The_window_nudge_is_big_enough_to_see()
    {
        Assert.True(WindowEligibility.Amplitude >= 10);
    }

    [Fact]
    public void Using_the_pc_does_not_change_the_reason_while_the_kind_is_not_due_or_a_setting_blocks_it()
    {
        var r = new CoordRig();
        AddWindow(r);
        var active = false;
        r.Evaluate = k =>
        {
            if (active) return Deny(PrankBlockReason.UserActive); // the gate checks idle before the icon settings
            return k == PrankKind.Icons ? Deny(PrankBlockReason.AlignToGridOn) : CoordRig.Allow;
        };
        r.Coord.Start();
        r.Coord.Tick(); // windows runs, the others wait
        for (var i = 0; i < 5; i++) { r.Advance(1); r.Coord.Tick(); }
        var icons = r.Coord.Explain(PrankKind.Icons);
        var windows = r.Coord.Explain(PrankKind.Windows);
        Assert.Equal("blocked: AlignToGridOn", icons);
        Assert.StartsWith("waiting: its turn", windows);
        for (var flip = 0; flip < 10; flip++)
        {
            active = !active;
            r.Advance(1);
            r.Coord.Tick();
            Assert.Equal(icons, r.Coord.Explain(PrankKind.Icons));
            Assert.Equal(windows, r.Coord.Explain(PrankKind.Windows));
        }
    }
}
