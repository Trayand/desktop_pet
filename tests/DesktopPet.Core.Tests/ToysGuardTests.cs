using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Toys (0.3.0) safety wiring pinned in source: the toy code reads the cursor only while a toy is out and never moves it or starts
/// the cursor prank; it adds no timer, thread or environment seam (idle CPU stays near zero with no toy out); panic and hide put
/// every toy away; pause hides them; the laser and treat windows are click-through and the ball window is not.
/// </summary>
public class ToysGuardTests
{
    private static string Root => PetSources.FindRepoRoot();
    private static string App(string f) => File.ReadAllText(Path.Combine(Root, "src", "DesktopPet.App", f));
    private static string Win(string f) => File.ReadAllText(Path.Combine(Root, "src", "DesktopPet.Platform.Windows", f));
    private static int Count(string s, string token) => Regex.Matches(s, Regex.Escape(token)).Count;

    private static string ToyFiles() => App("PetController.Toys.cs") + App("PetInstance.Toys.cs");

    /// <summary>Code only: line comments and doc comments removed, so prose like "no timer" does not count.</summary>
    private static string Code(string s) => Regex.Replace(s, @"//.*$", "", RegexOptions.Multiline);

    [Fact]
    public void Toy_code_reads_the_cursor_only_through_ToyPointer_and_only_with_a_toy_out()
    {
        var all = PetSources.Controller();
        Count(all, "ToyPointer.TryRead(").ShouldBe(2); // laser turn-on, per-frame toy tick
        Count(App("PetController.Toys.cs"), "ToyPointer.TryRead(").ShouldBe(2);
        var tick = App("PetController.Toys.cs");
        var body = tick[tick.IndexOf("private void TickToys(", StringComparison.Ordinal)..];
        body.IndexOf("if (!ToysOut) return;", StringComparison.Ordinal)
            .ShouldBeLessThan(body.IndexOf("ToyPointer.TryRead(", StringComparison.Ordinal));
    }

    [Fact]
    public void Toys_never_move_the_cursor_or_start_the_cursor_prank()
    {
        var s = Code(ToyFiles() + Win("ToyWindow.cs") + Win("ToySprites.cs"));
        foreach (var bad in new[] { "SetCursorPos", "SendInput", "ClipCursor", "CursorGrabMachine", "StartCursorGrab", "BeginCursorPrank", "_agent.SetCursor(", "OnPanic(" })
            s.ShouldNotContain(bad, Case.Sensitive);
        // the only prank call the toys make is the stop-and-restore one used when a toy comes out
        Regex.Matches(ToyFiles(), @"_prank\.(\w+)").Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x)
            .ShouldBe(new[] { "Active", "CursorGrabActive", "OnPause" });
    }

    [Fact]
    public void Toys_add_no_timer_thread_or_environment_seam()
    {
        var s = Code(ToyFiles() + Win("ToyWindow.cs") + Win("ToySprites.cs"));
        foreach (var bad in new[] { "Timer", "Thread", "Task.", "_loop.", "Environment.", "async ", "await " })
            s.ShouldNotContain(bad, Case.Sensitive);
        foreach (var f in Directory.EnumerateFiles(Path.Combine(Root, "src", "DesktopPet.Core", "Toys"), "*.cs"))
        {
            var c = Code(File.ReadAllText(f));
            foreach (var bad in new[] { "Timer", "Thread", "Task.", "Environment.", "DateTime.Now", "DateTimeOffset.Now", "DateTime.UtcNow" })
                c.ShouldNotContain(bad, Case.Sensitive, Path.GetFileName(f));
        }
    }

    [Fact]
    public void The_loop_only_runs_fast_for_toys_while_one_is_out()
    {
        var c = App("PetController.cs");
        c.ShouldContain("TickToys(now);");
        c.ShouldContain("|| ToysNeedFrames;");
        App("PetController.Toys.cs").ShouldContain("ToysNeedFrames => ToysOut && !_disposed && !ToysBlocked && ToysBusy;");
    }

    [Fact]
    public void Panic_and_hide_put_every_toy_away_and_pause_hides_them()
    {
        var c = App("PetController.cs");
        var conceal = c[c.IndexOf("public void Conceal(HideReason reason)", StringComparison.Ordinal)..];
        conceal = conceal[..conceal.IndexOf("\n    }", StringComparison.Ordinal)];
        conceal.ShouldContain("PutToysAway(reason == HideReason.Panic ? \"panic\" : \"hide\");");
        c.ShouldContain("SyncToysOnPause();");
        c.ShouldContain("DisposeToys();");
    }

    [Fact]
    public void Pranks_and_work_watch_wait_while_a_toy_is_out()
    {
        App("PetController.cs").ShouldContain("_pause.IsPaused || ToysOut,");
        App("PetController.WorkWatch.cs").ShouldContain("if (ToysOut) return;");
        App("PetController.Toys.cs").ShouldContain("public bool ToysActive");
    }

    [Fact]
    public void Laser_and_treat_windows_are_click_through_the_ball_window_is_not()
    {
        var t = App("PetController.Toys.cs");
        Count(t, "ToyWindow.Create(clickThrough: true)").ShouldBe(2);  // laser dot, falling treats
        Count(t, "ToyWindow.Create(clickThrough: false)").ShouldBe(1); // the ball (per-pixel hit test)
        var w = Win("ToyWindow.cs");
        w.ShouldContain("WS_EX_TRANSPARENT");
        w.ShouldContain("HTTRANSPARENT");
    }

    [Fact]
    public void Pet_play_stands_aside_while_a_toy_is_out()
    {
        var play = App("PetController.PetPlay.cs");
        var at = play.IndexOf("private void UpdatePetPlay(", StringComparison.Ordinal);
        at.ShouldBeGreaterThan(0);
        var body = play.Substring(at, Math.Min(600, play.Length - at));
        body.ShouldContain("PetPlaySuppressed = ToysActive");
    }

    [Fact]
    public void Toys_hide_at_once_when_a_fullscreen_window_hides_the_pets()
    {
        var c = App("PetController.cs");
        var at = c.IndexOf("private void EvaluateFullscreen(", StringComparison.Ordinal);
        at.ShouldBeGreaterThan(0);
        var next = c.IndexOf("\n    }\n", at, StringComparison.Ordinal);
        c.Substring(at, next - at).ShouldContain("SyncToysOnPause();");
    }

    [Fact]
    public void A_meal_or_a_pounce_is_never_cut_by_another_toy_being_out()
    {
        var t = App("PetController.Toys.cs");
        var tick = t[t.IndexOf("private void TickToys(", StringComparison.Ordinal)..];
        tick = tick[..tick.IndexOf("\n    }", StringComparison.Ordinal)];
        tick.ShouldContain("ToyPlayStage.Pounce or ToyPlayStage.Eat) Order(p);");
        tick.IndexOf("ToyPlayStage.Eat) Order(p);", StringComparison.Ordinal)
            .ShouldBeLessThan(tick.IndexOf("ToyStop()", StringComparison.Ordinal));
    }

    [Fact]
    public void A_ball_lying_still_asks_for_no_moving_frame_rate()
    {
        var t = App("PetController.Toys.cs");
        t.ShouldContain("private bool ToysNeedFrames => ToysOut && !_disposed && !ToysBlocked && ToysBusy;");
        t.ShouldContain("_ball is { State: not BallState.Resting }");
    }

    [Fact]
    public void A_ball_left_held_after_a_hidden_drag_drops_instead_of_hanging()
    {
        var t = App("PetController.Toys.cs");
        var tick = t[t.IndexOf("private void TickBall(", StringComparison.Ordinal)..];
        tick.ShouldContain("if (ball.State == BallState.Held && !_ballDrag.IsPressed)");
    }

    [Fact]
    public void A_tray_throw_starts_the_race_and_only_a_real_delivery_earns_a_heart()
    {
        var t = App("PetController.Toys.cs");
        var tray = t[t.IndexOf("private void ThrowBallFromTray(", StringComparison.Ordinal)..];
        tray = tray[..tray.IndexOf("\n    }", StringComparison.Ordinal)];
        tray.ShouldContain("_fetch.StartRace(now);");
        t.ShouldContain("if (ev.Arrived && FindPet(ev.PetId) is { } giver) giver.ToyBroughtBall(now);");
    }

    [Fact]
    public void Pet_play_ends_on_a_movement_mode_switch_and_frees_both_pets_on_an_early_end()
    {
        var play = App("PetController.PetPlay.cs");
        play.ShouldContain("s.Mode != _movement");
        play.ShouldContain("if (step.ForA.Kind == PlayOrderKind.Keep && step.ForB.Kind == PlayOrderKind.Keep)");
    }
}
