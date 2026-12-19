using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 07-16 source guards (T-07-76..79): the prank coordinator is wired to every stop trigger, the controller never
/// names the writer or the verified constants, the constructor never starts the replay, and 0x8 stays the only unlock.
/// Token presence and relative order only, so refactors do not cause false failures.
/// </summary>
public class PrankWiringGuardTests
{
    private static readonly string[] Triggers =
    {
        "_prank.OnPanic", "_prank.OnPause", "_prank.OnFullscreenStart", "_prank.OnLock", "_prank.OnUnlock",
        "_prank.OnTaskbarCreated", "_prank.OnResume",
    };

    private static readonly string[] Required =
    {
        "StartPranks", "PrankEvaluation.Evaluate", "UntilPrankDue", "SubscribePrankNotices", "RestoreIcons",
        "ReportFailure(\"prank\"", "DisconnectLockFallback",
    };

    private static readonly string[] Forbidden =
    {
        "PrankVerification", "IDesktopIconWriter", "MoveIcon", "SelectAndPositionItems", "SetCursorPos", "ClipCursor",
        "SetWindowPos", "SetWindowsHookEx",
    };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    private static string Controller() => PetSources.Controller();

    private static string Window() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Platform.Windows", "PetWindow.cs"));

    /// <summary>Pure helper: required tokens that are missing and forbidden tokens that are present.</summary>
    internal static List<string> Violations(string source)
    {
        var v = new List<string>();
        foreach (var t in Triggers.Concat(Required))
            if (!source.Contains(t, StringComparison.Ordinal)) v.Add("missing: " + t);
        foreach (var f in Forbidden)
            if (source.Contains(f, StringComparison.Ordinal)) v.Add("forbidden: " + f);
        return v;
    }

    /// <summary>Text of a method from its signature line up to the next 4-space-indented closing brace.</summary>
    private static string Body(string source, string signature)
    {
        var at = source.IndexOf(signature, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0, "signature not found: " + signature);
        var m = Regex.Match(source[at..], @"\r?\n    \}");
        m.Success.ShouldBeTrue();
        return source.Substring(at, m.Index + m.Length);
    }

    // ---- wiring group (Task 2) ----

    [Fact]
    public void Controller_has_no_violations() => Violations(Controller()).ShouldBeEmpty();

    [Fact]
    public void Constructor_does_not_start_the_replay()
    {
        var src = Controller();
        var start = src.IndexOf("public PetController(", StringComparison.Ordinal);
        var end = src.IndexOf("private void GuardedSave", start, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0);
        end.ShouldBeGreaterThan(start);
        src[start..end].ShouldNotContain("_prank.Start(");
        src[start..end].ShouldNotContain("StartPranks(");
    }

    [Fact]
    public void Start_is_called_only_from_StartPranks()
    {
        var src = Controller();
        Regex.Matches(src, Regex.Escape("_prank.Start(")).Count.ShouldBe(1);
        Body(src, "public void StartPranks()").ShouldContain("_prank.Start(");
    }

    [Fact]
    public void Writer_is_obtained_only_through_the_factory()
    {
        var src = Controller();
        src.ShouldContain("DesktopShellFactory.WriterOf(");
        src.ShouldNotContain("IDesktopIconWriter");
    }

    [Fact]
    public void Prank_pump_failure_is_budgeted_and_stops_pranks()
    {
        var body = Body(Controller(), "private void PumpPranks()");
        body.ShouldContain("ReportFailure(\"prank\"");
        body.ShouldContain("_prank.OnPause()");
    }

    [Fact]
    public void Pump_runs_from_both_the_normal_and_the_hidden_tick()
    {
        var src = Controller();
        Body(src, "private void Tick()").ShouldContain("PumpPranks()");
        Body(src, "private void TickHidden()").ShouldContain("PumpPranks()");
    }

    [Fact]
    public void Dispose_stops_pranks_before_other_disposals()
    {
        var body = Body(Controller(), "public void Dispose()");
        var prank = body.IndexOf("_prank.Dispose()", StringComparison.Ordinal);
        prank.ShouldBeGreaterThanOrEqualTo(0);
        prank.ShouldBeLessThan(body.IndexOf("_tracker?.Dispose()", StringComparison.Ordinal));
        prank.ShouldBeLessThan(body.IndexOf("_window.Dispose()", StringComparison.Ordinal));
    }

    [Fact]
    public void Synthetic_bad_sources_are_flagged()
    {
        var bad = string.Join(' ', Triggers.Concat(Required)) + " PrankVerification IDesktopIconWriter SetCursorPos";
        var v = Violations(bad);
        v.ShouldContain("forbidden: PrankVerification");
        v.ShouldContain("forbidden: IDesktopIconWriter");
        v.ShouldContain("forbidden: SetCursorPos");
        Violations("class Empty {}").Count.ShouldBe(Triggers.Length + Required.Length);
    }

    // ---- trigger group (Task 3) ----

    [Fact]
    public void All_seven_triggers_are_present() =>
        Triggers.Where(t => !Controller().Contains(t, StringComparison.Ordinal)).ShouldBeEmpty();

    [Fact]
    public void Conceal_stops_pranks_before_any_hide_work()
    {
        var body = Body(Controller(), "public void Conceal(HideReason reason)");
        var panic = body.IndexOf("_prank.OnPanic", StringComparison.Ordinal);
        panic.ShouldBeGreaterThanOrEqualTo(0);
        panic.ShouldBeLessThan(body.IndexOf("_vis.Set(reason", StringComparison.Ordinal));
        panic.ShouldBeLessThan(body.IndexOf("AbortIconPlay(", StringComparison.Ordinal));
    }

    [Fact]
    public void Shared_exit_still_clears_lock_and_display_off_only_on_session_unlock()
    {
        var body = Body(Controller(), "private void ExitSystemPause(");
        body.ShouldContain("if (e == WorldEvent.SessionUnlock) _pause.Exit(PauseReason.Lock | PauseReason.DisplayOff);");
        body.ShouldContain("_disconnectFallback.Reset()");
        body.ShouldContain("_prank.OnUnlock()");
    }

    [Fact]
    public void Disconnect_fallback_path_clears_only_the_lock_reason()
    {
        var src = Controller();
        src.ShouldContain("_disconnectFallback.NoteCode(");
        src.ShouldContain("_disconnectFallback.ShouldClear(");
        var body = Body(src, "private void ExitDisconnectLock()");
        body.ShouldContain("_pause.Exit(PauseReason.Lock);");
        body.ShouldNotContain("PauseReason.DisplayOff");
        body.ShouldNotContain("Lock |");
    }

    [Fact]
    public void Window_raises_session_unlock_exactly_once_on_the_0x8_test()
    {
        var src = Window();
        Regex.Matches(src, Regex.Escape("WorldEvent.SessionUnlock")).Count.ShouldBe(1);
        var line = src.Split('\n').Single(l => l.Contains("WorldEvent.SessionUnlock", StringComparison.Ordinal));
        line.ShouldContain("WTS_SESSION_UNLOCK");
        Regex.Matches(src, @"WTS_\w*DISCONNECT").Count.ShouldBeGreaterThanOrEqualTo(2);
        src.ShouldNotContain("WTS_CONSOLE_CONNECT");
        src.ShouldNotContain("WTS_REMOTE_CONNECT");
    }

    [Fact]
    public void Window_observes_every_code_before_the_world_event_mapping()
    {
        var src = Window();
        var observe = src.IndexOf("SafeObserveSessionCode(ws", StringComparison.Ordinal);
        observe.ShouldBeGreaterThanOrEqualTo(0);
        observe.ShouldBeLessThan(src.IndexOf("WorldEvent.SessionLock);", observe, StringComparison.Ordinal));
    }

    [Fact]
    public void Controller_subscribes_to_the_observed_codes_and_no_writer_type_is_named()
    {
        var src = Controller();
        src.ShouldContain("SessionCodeObserved +=");
        src.ShouldNotContain("PrankVerification");
        src.ShouldNotContain("IDesktopIconWriter");
    }

    [Fact]
    public void The_drawn_frame_is_pinned_to_the_grab_point()
    {
        // ADR-0018: the visual-match test mirrors the app's draw step; this keeps the app's draw step calling it.
        var src = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App", "PetInstance.Presentation.cs"));
        src.ShouldContain("var pos = PrankPinned(anim, index, mirror, TopLeft);");
    }
}
