using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 10-09 source guards over PetController.cs (REACT-02, D-14, D-16, D-18, D-28): press-free dodge, release-only ordering,
/// live gates, and unchanged loop and environment literals. Token presence and relative order only.
/// Relaxation (plan 10-10, D-28): the fact "controller does not yet contain ReactTimeOfDay, ReactBattery or ReactWindows"
/// was replaced by a fact that those three names (and PlayfulDodge) occur exactly once, inside ApplySettings.
/// </summary>
public class DodgeWiringGuardTests
{
    // Literals measured on 2026-11-07 against the then-current src (not recomputed from the code under test).
    private const int LoopHostConstructions = 1;
    private const int LoopScheduleCalls = 4;
    private const int PetControllerEnvReads = 4;
    private const int AppEnvReads = 9;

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

    private static string MethodBody(string source, string signature)
    {
        var at = source.IndexOf(signature, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0, "missing " + signature);
        var open = source.IndexOf('{', at);
        var depth = 0;
        for (var i = open; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}' && --depth == 0) return source.Substring(open + 1, i - open - 1);
        }
        throw new InvalidOperationException("unbalanced braces after " + signature);
    }

    private static readonly string[] PressForbidden = { "_dodge", "Decide(", "Commit(", "_dodgeRng", "Random", "TryDodge(" };

    [Fact]
    public void OnDownCore_captures_the_snapshot_before_wake_and_hold()
    {
        var body = MethodBody(Controller(), "private void OnDownCore(PxPoint cursor)");
        var snap = body.IndexOf("CaptureDodgeSnapshot(", StringComparison.Ordinal);
        snap.ShouldBeGreaterThanOrEqualTo(0);
        snap.ShouldBeLessThan(body.IndexOf("WakeFromAway()", StringComparison.Ordinal));
        snap.ShouldBeLessThan(body.IndexOf("_agent.Hold()", StringComparison.Ordinal));
        Count(body, "CaptureDodgeSnapshot(").ShouldBe(1);
    }

    [Theory]
    [InlineData("private void OnDownCore(PxPoint cursor)")]
    [InlineData("private void OnMoveCore(PxPoint cursor)")]
    [InlineData("private void RenderHeld()")]
    [InlineData("private void StepHeld()")]
    public void Press_move_and_held_code_never_decides_a_dodge(string signature)
    {
        var body = MethodBody(Controller(), signature);
        foreach (var token in PressForbidden) body.ShouldNotContain(token, customMessage: signature + " contains " + token);
    }

    [Fact]
    public void OnUpCore_calls_TryDodge_once_between_Cancel_and_HandlePlainClick()
    {
        var body = MethodBody(Controller(), "private void OnUpCore(PxPoint cursor)");
        Count(body, "TryDodge(").ShouldBe(1);
        var cancel = body.IndexOf("_agent.Cancel()", StringComparison.Ordinal);
        var dodge = body.IndexOf("TryDodge(", StringComparison.Ordinal);
        var click = body.IndexOf("HandlePlainClick(", StringComparison.Ordinal);
        cancel.ShouldBeGreaterThanOrEqualTo(0);
        cancel.ShouldBeLessThan(dodge);
        dodge.ShouldBeLessThan(click);
    }

    [Fact]
    public void HandlePlainClick_has_no_dodge()
    {
        var body = MethodBody(Controller(), "private void HandlePlainClick(PxPoint cursor)");
        body.ShouldNotContain("TryDodge");
        body.ShouldNotContain("_dodge");
    }

    [Fact]
    public void TryDodge_uses_the_policy_agent_commit_order_and_scale()
    {
        var body = MethodBody(Controller(), "private bool TryDodge(PxPoint cursor)");
        foreach (var t in new[] { "_dodge.Decide(", "_agent.Dodge(", "_dodge.Commit(", "_expr.NoteDodged()", "_scale", "ReportFailure(\"Dodge failed\"" })
            body.ShouldContain(t);
        body.IndexOf("_dodge.Commit(", StringComparison.Ordinal).ShouldBeGreaterThan(body.IndexOf("_agent.Dodge(", StringComparison.Ordinal));
        body.ShouldContain("_world.FreeRun(");
    }

    [Fact]
    public void TryDodge_presents_nothing_but_the_run()
    {
        var body = MethodBody(Controller(), "private bool TryDodge(PxPoint cursor)");
        foreach (var t in new[] { "_clicks", "OnPlainClick", "HandlePlainClick", "_fx.", "TryShowBubble", "ShowEmote", "Random.Shared" })
            body.ShouldNotContain(t);
        body.ShouldContain("\"React: dodge\"");
    }

    [Fact]
    public void CaptureDodgeSnapshot_reads_every_live_gate()
    {
        var body = MethodBody(Controller(), "private DodgeEligibility CaptureDodgeSnapshot()");
        foreach (var t in new[]
        {
            "_fsMonitors", "_fsGate", "_vis.IsHidden", "_vis.IsPanicLatched", "_paused", "_pause.IsPaused",
            "_prank.Active", "_prank.CursorGrabActive", "_prank.RestorePending", "_gliding", "_dragging", "_away.IsAway",
            "_sleeping", "_iconHold", "_trayGate.IsFrozen", "_agent.IsChasing",
        }) body.ShouldContain(t);
        foreach (var t in new[] { "Decide(", "Random", "_dodge." }) body.ShouldNotContain(t);
    }

    [Fact]
    public void CaptureDodgeSnapshot_guards_napping_sleeping_and_eating()
    {
        // W9: PetAgent.Dodge does not check Activity; this controller gate is the only protection.
        var body = MethodBody(Controller(), "private DodgeEligibility CaptureDodgeSnapshot()");
        body.ShouldContain("NappingOrSleepingOrEating");
        var line = body.Split('\n').First(l => l.Contains("NappingOrSleepingOrEating"));
        line.ShouldContain("_sleeping");
        line.ShouldContain("_agent.Activity");
    }

    [Fact]
    public void PlayfulDodge_and_the_three_reaction_settings_are_read_only_in_ApplySettings()
    {
        var src = Controller();
        var apply = MethodBody(src, "public void ApplySettings(AppSettingsFile s)");
        Count(src, "PlayfulDodge").ShouldBe(1);
        apply.ShouldContain("s.PlayfulDodge");
        foreach (var name in new[] { "ReactTimeOfDay", "ReactBattery", "ReactWindows" })
        {
            Count(src, name).ShouldBe(1, name);
            Count(apply, name).ShouldBe(1, name);
        }
    }

    [Fact]
    public void Loop_environment_and_blend_literals_are_unchanged()
    {
        var src = Controller();
        Count(src, "new LoopHost(").ShouldBe(LoopHostConstructions);
        Count(src, "_loop.Schedule(").ShouldBe(LoopScheduleCalls);
        Count(src, "Environment.GetEnvironmentVariable").ShouldBe(PetControllerEnvReads);
        AppSources().Sum(f => Count(File.ReadAllText(f), "Environment.GetEnvironmentVariable")).ShouldBe(AppEnvReads);
        Count(src, "ExpressiveAnimations").ShouldBe(2);
        Count(src, "_agent.SetBias(").ShouldBe(2);
        Count(src, "_agent.SetDurationScale(").ShouldBe(2);
        Count(src, "_blend.").ShouldBe(5);
        src.Split('\n').Count(l => l.Contains("_blend.")).ShouldBe(4);
        // 'UntilReactionBoundary' absence assertion removed deliberately by plan 10-11 (ReactionBoundaryGuardTests owns it).
    }

    [Fact]
    public void ScheduleNext_is_untouched_by_the_dodge()
    {
        var body = MethodBody(Controller(), "private void ScheduleNext()");
        body.ShouldNotContain("_dodge");
        body.ShouldNotContain("TryDodge");
        body.ShouldNotContain("Dodge");
    }

    [Fact]
    public void New_dodge_code_uses_no_forbidden_tokens()
    {
        var src = Controller();
        var bodies = MethodBody(src, "private DodgeEligibility CaptureDodgeSnapshot()")
                     + MethodBody(src, "private bool TryDodge(PxPoint cursor)");
        foreach (var t in new[]
        {
            "PrankVerification", "PrankGate", "IDesktopIconWriter", "MoveIcon", "SelectAndPositionItems", "SetCursorPos",
            "ClipCursor", "SetWindowPos", "SetWindowsHookEx", "LVM_", "VirtualAllocEx", "ReadProcessMemory",
        }) bodies.ShouldNotContain(t);
        Count(src, "SetWindowsHookEx").ShouldBe(0);
    }
}
