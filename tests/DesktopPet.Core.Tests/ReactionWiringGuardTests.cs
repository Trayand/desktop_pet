using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 10-10 source guards over PetController.cs (REACT-01, D-06..D-11, D-14, D-19, D-21, D-22, D-23, D-28): gate list, call order,
/// call sites, lazy reads and unchanged loop literals. Token presence and relative order only; nothing here runs the app.
/// </summary>
public class ReactionWiringGuardTests
{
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

    private static IEnumerable<string> AppSources()
    {
        var root = Path.Combine(FindRepoRoot(), "src", "DesktopPet.App");
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"));
    }

    private static int Count(string s, string token) => Regex.Matches(s, Regex.Escape(token)).Count;

    /// <summary>Brace-matched body; an expression-bodied member (=> ... ;) returns its expression.</summary>
    internal static string MethodBody(string source, string signature)
    {
        var at = source.IndexOf(signature, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0, "missing " + signature);
        var afterSig = at + signature.Length;
        var arrow = source.IndexOf("=>", afterSig, StringComparison.Ordinal);
        var firstBrace = source.IndexOf('{', afterSig);
        if (arrow >= 0 && (firstBrace < 0 || arrow < firstBrace))
            return source.Substring(arrow, source.IndexOf(';', arrow) - arrow);
        var depth = 0;
        for (var i = firstBrace; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}' && --depth == 0) return source.Substring(firstBrace + 1, i - firstBrace - 1);
        }
        throw new InvalidOperationException("unbalanced braces after " + signature);
    }

    private static readonly string[] HelperSignatures =
    {
        "private void ShowReaction(ReactionPlan plan, TimeSpan now)",
        "private void FeedWindowReaction()",
        "private void OnWindowClosedReaction(long id)",
        "private void PollTimeReaction(TimeSpan now)",
        "private void PollBatteryReaction(TimeSpan now)",
        "private ReactionGates ReactionGatesNow()",
        "private bool ReactionBubbleSuppressed()",
        "private static DateTimeOffset ReactionNow()",
    };

    internal static IReadOnlyList<string> HelperBodies(string src) => HelperSignatures.Select(s => MethodBody(src, s)).ToList();

    [Fact]
    public void One_coordinator_field_and_one_construction_with_ReactionNow_and_local_zone()
    {
        var src = Controller();
        Count(src, "private readonly ReactionCoordinator _react").ShouldBe(1);
        Count(src, "new ReactionCoordinator(").ShouldBe(1);
        src.ShouldContain("new ReactionCoordinator(ReactionNow(), TimeZoneInfo.Local)");
    }

    [Fact]
    public void Reaction_settings_are_read_only_inside_ApplySettings()
    {
        var src = Controller();
        var body = MethodBody(src, "public void ApplySettings(AppSettingsFile s)");
        foreach (var t in new[] { "s.ReactTimeOfDay", "s.ReactBattery", "s.ReactWindows", "s.PlayfulDodge" })
        {
            Count(src, t).ShouldBe(1, t);
            body.ShouldContain(t);
        }
    }

    [Fact]
    public void ShowReaction_is_defined_once_and_called_only_from_the_four_callers()
    {
        var src = Controller();
        Count(src, "private void ShowReaction(").ShouldBe(1);
        Count(src, "ShowReaction(").ShouldBe(5); // 10-14 deliberate: was 4 -> 5 (definition + three feeders + the window-close handler)
        foreach (var sig in new[] { "private void PollTimeReaction(TimeSpan now)", "private void PollBatteryReaction(TimeSpan now)", "private void FeedWindowReaction()", "private void OnWindowClosedReaction(long id)" })
            Count(MethodBody(src, sig), "ShowReaction(").ShouldBe(1, sig);
    }

    [Fact]
    public void OnWindowClosed_is_called_once_inside_the_close_handler_and_uses_ids_only()
    {
        var src = Controller();
        Count(src, "_react.OnWindowClosed(").ShouldBe(1);
        var body = MethodBody(src, "private void OnWindowClosedReaction(long id)");
        body.ShouldContain("_react.OnWindowClosed(");
        foreach (var t in new[] { "Title", "Frame", "WindowRect", "ToString" }) body.ShouldNotContain(t);
        Count(src, "_tracker.WindowClosed += OnWindowClosedReaction;").ShouldBe(1);
    }

    [Fact]
    public void PollTime_is_called_in_PollTimeReaction_which_both_Tick_and_TickHidden_call()
    {
        var src = Controller();
        Count(src, "_react.PollTime(").ShouldBe(1);
        MethodBody(src, "private void PollTimeReaction(TimeSpan now)").ShouldContain("_react.PollTime(");
        Count(MethodBody(src, "private void Tick()"), "PollTimeReaction(").ShouldBe(1);
        Count(MethodBody(src, "private void TickHidden()"), "PollTimeReaction(").ShouldBe(1);
        Count(src, "PollTimeReaction(").ShouldBe(3); // definition + Tick + TickHidden
    }

    [Fact]
    public void In_Tick_the_time_poll_precedes_TickEffects_and_the_battery_poll_follows_it()
    {
        var body = MethodBody(Controller(), "private void Tick()");
        var nowAt = body.IndexOf("var now = _proc.Elapsed;", StringComparison.Ordinal);
        var time = body.IndexOf("PollTimeReaction(", StringComparison.Ordinal);
        var effects = body.IndexOf("TickEffects(", StringComparison.Ordinal);
        var battery = body.IndexOf("PollBatteryReaction(", StringComparison.Ordinal);
        nowAt.ShouldBeGreaterThanOrEqualTo(0);
        nowAt.ShouldBeLessThan(time);
        time.ShouldBeLessThan(effects);
        effects.ShouldBeLessThan(battery);
        Count(body, "PollBatteryReaction(").ShouldBe(1);
    }

    [Fact]
    public void PollTimeReaction_has_no_early_return_before_the_coordinator_call()
    {
        var body = MethodBody(Controller(), "private void PollTimeReaction(TimeSpan now)");
        var call = body.IndexOf("_react.PollTime(", StringComparison.Ordinal);
        call.ShouldBeGreaterThanOrEqualTo(0);
        body.Substring(0, call).ShouldNotContain("return");
    }

    [Fact]
    public void Battery_is_read_once_lazily_after_BatteryReadDue_and_only_from_Tick()
    {
        var src = Controller();
        Count(src, "BatteryProbe.TryRead(").ShouldBe(1);
        var body = MethodBody(src, "private void PollBatteryReaction(TimeSpan now)");
        var due = body.IndexOf("_react.BatteryReadDue(", StringComparison.Ordinal);
        var read = body.IndexOf("BatteryProbe.TryRead(", StringComparison.Ordinal);
        due.ShouldBeGreaterThanOrEqualTo(0);
        due.ShouldBeLessThan(read);
        body.ShouldContain("_react.OnBatteryReading(");
        Count(src, "PollBatteryReaction(").ShouldBe(2); // definition + Tick
        MethodBody(src, "private void TickHidden()").ShouldNotContain("PollBatteryReaction(");
    }

    [Fact]
    public void Quiet_time_probe_has_a_third_site_inside_ReactionBubbleSuppressed_called_before_TryShowBubble()
    {
        var src = Controller();
        Count(src, "NotificationStateProbe.Read(").ShouldBe(3);
        MethodBody(src, "private bool ReactionBubbleSuppressed()").ShouldContain("NotificationStateProbe.Read(");
        Count(src, "ReactionBubbleSuppressed(").ShouldBe(2); // definition + ShowReaction
        var show = MethodBody(src, "private void ShowReaction(ReactionPlan plan, TimeSpan now)");
        var suppress = show.IndexOf("ReactionBubbleSuppressed(", StringComparison.Ordinal);
        suppress.ShouldBeGreaterThanOrEqualTo(0);
        suppress.ShouldBeLessThan(show.IndexOf("TryShowBubble(", StringComparison.Ordinal));
        MethodBody(src, "private bool ReactionBubbleSuppressed()").ShouldContain("ReactionSuppression.SuppressBubble(");
    }

    [Fact]
    public void ShowReaction_presents_through_the_expression_state_and_the_non_critical_bubble_path()
    {
        var body = MethodBody(Controller(), "private void ShowReaction(ReactionPlan plan, TimeSpan now)");
        body.ShouldContain("_expr.NoteReaction(plan.Kind)");
        body.ShouldContain("TryShowBubble(");
        body.ShouldContain("critical: false");
        body.ShouldContain("_fx.ShowEmote(");
        body.ShouldNotContain("critical: true");
    }

    [Fact]
    public void Window_feed_sits_after_EvaluateFullscreen_and_before_the_hidden_early_return()
    {
        // D-33 (plan 11-09): coordinator feeds once, then calls the per-pet method that owns the hidden early return.
        var body = MethodBody(Controller(), "private void RefreshSurfaces()");
        var fs = body.IndexOf("EvaluateFullscreen();", StringComparison.Ordinal);
        var feed = body.IndexOf("FeedWindowReaction();", StringComparison.Ordinal);
        var perPet = body.IndexOf("RefreshPetSurfaces()", StringComparison.Ordinal);
        fs.ShouldBeGreaterThanOrEqualTo(0);
        fs.ShouldBeLessThan(feed);
        feed.ShouldBeLessThan(perPet);
        MethodBody(Controller(), "internal void RefreshPetSurfaces()").ShouldContain("if (_vis.IsHidden) return;");
        Count(Controller(), "_react.OnWindows(").ShouldBe(1);
    }

    [Fact]
    public void Window_feed_takes_ids_and_the_floor_filter_only()
    {
        var body = MethodBody(Controller(), "private void FeedWindowReaction()");
        body.ShouldContain("f.Id");
        body.ShouldContain("WindowSurfaceFilter.IsFloorCandidate(f)");
        body.ShouldContain("ClickThrough");
        foreach (var t in new[] { "f.Frame", "f.WindowRect", "ToString", "Title" }) body.ShouldNotContain(t);
        Count(Controller(), "private readonly List<long> _reactAllIds").ShouldBe(1);
        Count(Controller(), "private readonly List<long> _reactCountableIds").ShouldBe(1);
    }

    [Fact]
    public void NoteSettle_is_called_in_Revalidate_before_RefreshSurfaces_for_the_six_events()
    {
        var body = MethodBody(Controller(), "private void Revalidate(WorldEvent reason)");
        var settle = body.IndexOf("_react.NoteSettle(", StringComparison.Ordinal);
        settle.ShouldBeGreaterThanOrEqualTo(0);
        settle.ShouldBeLessThan(body.IndexOf("RefreshSurfaces()", StringComparison.Ordinal));
        var cond = body.Substring(0, settle);
        cond = cond.Substring(cond.LastIndexOf("RefreshWorld(", StringComparison.Ordinal));
        foreach (var e in new[] { "DisplayChange", "DpiChange", "PowerResume", "SessionUnlock", "DisplayOn", "TaskbarCreated" })
            cond.ShouldContain("WorldEvent." + e);
        Count(Controller(), "_react.NoteSettle(").ShouldBe(1);
    }

    [Theory]
    [InlineData("private void ScheduleNext()")]
    [InlineData("private void OnDownCore(PxPoint cursor)")]
    [InlineData("private void OnUpCore(PxPoint cursor)")]
    [InlineData("private void OnMoveCore(PxPoint cursor)")]
    [InlineData("private void RenderHeld()")]
    [InlineData("private void StepHeld()")]
    [InlineData("private void HandlePlainClick(PxPoint cursor)")]
    public void Input_and_schedule_code_never_touches_the_reaction_feed(string signature)
    {
        var body = MethodBody(Controller(), signature);
        // Plan 10-11 deliberately allows the one read-only deadline query in ScheduleNext (D-20); nothing else of _react.
        if (signature == "private void ScheduleNext()")
        {
            Count(body, "_react.").ShouldBe(1); // _reactSettings is the only other mention
            body.ShouldContain("_react.UntilReactionBoundary(");
        }
        else body.ShouldNotContain("_react");
        body.ShouldNotContain("ShowReaction");
    }

    [Fact]
    public void ReactionGatesNow_mentions_every_gate_member_with_the_dodge_snapshot_sources()
    {
        var body = MethodBody(Controller(), "private ReactionGates ReactionGatesNow()");
        foreach (var t in new[]
        {
            "Fullscreen:", "Hidden:", "PanicLatched:", "Paused:", "Away:", "DraggingOrPressed:", "Gliding:",
            "NappingOrSleepingOrEating:", "PrankBusy:", "IconHold:", "Frozen:",
            "_fsMonitors", "_fsGate", "_vis.IsHidden", "_vis.IsPanicLatched", "_paused", "_pause.IsPaused", "_away.IsAway",
            "_drag.IsPressed", "_dragging", "_gliding", "_sleeping", "_agent.Activity", "_prank.Active", "_prank.CursorGrabActive",
            "_prank.RestorePending", "_iconHold", "_trayGate.IsFrozen",
        }) body.ShouldContain(t);
    }

    [Fact]
    public void Loop_environment_and_blend_literals_are_unchanged_and_the_wall_clock_is_read_once()
    {
        var src = Controller();
        Count(src, "new LoopHost(").ShouldBe(1);
        Count(src, "_loop.Schedule(").ShouldBe(4);
        Count(src, "Environment.GetEnvironmentVariable").ShouldBe(4);
        AppSources().Sum(f => Count(File.ReadAllText(f), "Environment.GetEnvironmentVariable")).ShouldBe(9);
        Count(src, "ExpressiveAnimations").ShouldBe(2);
        Count(src, "_agent.SetBias(").ShouldBe(2);
        Count(src, "_agent.SetDurationScale(").ShouldBe(2);
        Count(src, "_blend.").ShouldBe(5);
        src.Split('\n').Count(l => l.Contains("_blend.")).ShouldBe(4);
        Count(src, "DateTimeOffset.Now").ShouldBe(1);
        MethodBody(src, "private static DateTimeOffset ReactionNow()").ShouldContain("DateTimeOffset.Now");
    }

    // The 'UntilReactionBoundary absent from the controller' fact was removed deliberately by plan 10-11
    // (see ReactionBoundaryGuardTests for the one-occurrence, default-branch-only rule).

    [Fact]
    public void Reaction_feed_adds_no_timer_hook_or_notification_registration()
    {
        var src = Controller();
        var bodies = string.Concat(HelperBodies(src));
        foreach (var t in new[] { "Timer", "SetWinEventHook", "SetWindowsHookEx", "RegisterPowerSettingNotification", "Task.Run", "PrankVerification", "Wmi", "ManagementObject" })
            bodies.ShouldNotContain(t);
    }
}
