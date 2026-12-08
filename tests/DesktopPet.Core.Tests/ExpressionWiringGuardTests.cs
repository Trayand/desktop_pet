using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 09-10 source guards over PetController.cs (D-03, D-04, D-24, D-26, D-27): single ExpressionState, emotion-composed
/// bias, live setting plumbing, no new deadlines, no new glyphs or environment reads. Token presence and counts only.
/// Ownership of the ScheduleNext rule: 09-10 (wave 3) forbids every branch; 09-11 (wave 4) relaxes only the dragging and
/// pressed branches; 09-12 (wave 5) additionally relaxes the default branch. Each edits this file only in its own wave.
/// </summary>
public class ExpressionWiringGuardTests
{
    // Literals measured on 2026-11-07 against the then-current src (not recomputed from the code under test).
    private const int LoopHostConstructions = 1;      // `new LoopHost(`, all in PetController.cs
    private const int LoopScheduleCalls = 4;          // `_loop.Schedule(`, all in PetController.cs
    private const int PetControllerEnvReads = 4;      // FAULT_INJECT, PAUSE_TIMEOUT_SECONDS, NEEDS_TIMESCALE, REST_ONLY
    private const int AppEnvReads = 9;                // App.axaml.cs 3, PetController.cs 4, SettingsHost.cs 1, VelopackUpdateSource.cs 1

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

    private static IEnumerable<string> SourceFiles(string sub = "")
    {
        var root = Path.Combine(FindRepoRoot(), "src", sub);
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"));
    }

    private static int Count(string s, string token) => Regex.Matches(s, Regex.Escape(token)).Count;

    private static int CountIn(IEnumerable<string> files, string token) => files.Sum(f => Count(File.ReadAllText(f), token));

    /// <summary>Body (between the braces) of a method found by its signature text, by brace matching.</summary>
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

    private static readonly string[] BranchNames =
        { "system-pause", "hidden", "sleeping", "gliding", "icon-hold", "dragging", "pressed", "default" };

    /// <summary>One named branch body of the ScheduleNext else-if chain (extracted by brace matching).</summary>
    private static string ScheduleBranch(string name)
    {
        var body = MethodBody(Controller(), "private void ScheduleNext()");
        var depth = 0;
        var headerStart = 0;
        var openAt = -1;
        string header = "";
        foreach (var i in Enumerable.Range(0, body.Length))
        {
            var ch = body[i];
            if (ch == '{')
            {
                if (depth++ == 0) { header = body.Substring(headerStart, i - headerStart).Trim(); openAt = i; }
            }
            else if (ch == '}' && --depth == 0)
            {
                if (BranchOf(header) == name) return body.Substring(openAt + 1, i - openAt - 1);
                headerStart = i + 1;
            }
        }
        throw new InvalidOperationException("no ScheduleNext branch named " + name);
    }

    private static string BranchOf(string header)
    {
        if (header == "else") return "default";
        if (header.Contains("_pause.IsPaused", StringComparison.Ordinal) && !header.Contains("else", StringComparison.Ordinal)) return "system-pause";
        if (header.Contains("_vis.IsHidden", StringComparison.Ordinal)) return "hidden";
        if (header.Contains("_sleeping", StringComparison.Ordinal)) return "sleeping";
        if (header.Contains("_gliding", StringComparison.Ordinal)) return "gliding";
        if (header.Contains("_iconHold", StringComparison.Ordinal)) return "icon-hold";
        if (header.Contains("_dragging", StringComparison.Ordinal)) return "dragging";
        if (header.Contains("_paused", StringComparison.Ordinal) && header.Contains("_drag.IsPressed", StringComparison.Ordinal)) return "pressed";
        return "?";
    }

    [Fact]
    public void Branch_extractor_finds_all_eight_branches()
    {
        foreach (var name in BranchNames) ScheduleBranch(name).Length.ShouldBeGreaterThan(20, name);
    }

    [Theory]
    [InlineData("system-pause")]
    [InlineData("hidden")]
    [InlineData("sleeping")]
    [InlineData("gliding")]
    [InlineData("icon-hold")]
    public void Schedule_branch_has_no_expression_tokens_outside_default_dragging_and_pressed(string branch)
    {
        // 09-11 (B1): per-branch rule. 09-12 (wave 5) relaxed the default branch only (changed: "default" InlineData moved out).
        var body = ScheduleBranch(branch);
        foreach (var token in new[] { "_expr", "_blend", "Fidget", "Clip", "Emotion" })
            body.Contains(token, StringComparison.Ordinal).ShouldBeFalse($"{branch} branch contains {token}");
    }

    [Fact]
    public void Default_branch_requires_the_three_new_deadlines()
    {
        // 09-12 (D-32): UntilClip and UntilFidget are default-branch only (fidgets are Idle-only); UntilEmotionExpiry too.
        var body = ScheduleBranch("default");
        body.ShouldContain("UntilClip: _blend.UntilClip(");
        body.ShouldContain("UntilFidget: _blend.UntilFidget(");
        body.ShouldContain("UntilEmotionExpiry: _expr.UntilEmotionExpiry(");
    }

    [Theory]
    [InlineData("dragging")]
    [InlineData("pressed")]
    public void Dragging_and_pressed_branches_allow_only_the_grab_deadline_and_emotion_expiry_tokens(string branch)
    {
        // 09-12: the 09-11 allowance (_expr.Enabled, GrabClipDeadline) plus UntilEmotionExpiry; never UntilClip, UntilFidget or Fidget.
        var body = ScheduleBranch(branch);
        body.ShouldContain("_expr.Enabled");
        body.ShouldContain("GrabClipDeadline");
        body.ShouldContain("UntilEmotionExpiry: _expr.Enabled && !_paused ? _expr.UntilEmotionExpiry(");
        var rest = body.Replace("_expr.Enabled", "").Replace("GrabClipDeadline", "")
            .Replace("_expr.UntilEmotionExpiry", "").Replace("UntilEmotionExpiry", "");
        foreach (var token in new[] { "_expr", "_blend", "Fidget", "Clip", "Emotion", "ExpressionState" })
            rest.Contains(token, StringComparison.Ordinal).ShouldBeFalse($"{branch} branch contains {token}");
    }

    [Fact]
    public void Hidden_sleeping_gliding_icon_hold_and_system_pause_carry_none_of_the_expression_deadlines()
    {
        foreach (var branch in new[] { "system-pause", "hidden", "sleeping", "gliding", "icon-hold" })
        {
            var body = ScheduleBranch(branch);
            foreach (var token in new[] { "_expr", "_blend", "GrabClipDeadline", "UntilFrameChange", "UntilClip", "UntilFidget", "UntilEmotionExpiry" })
                body.Contains(token, StringComparison.Ordinal).ShouldBeFalse($"{branch} contains {token}");
        }
    }

    [Fact]
    public void ScheduleNext_as_a_whole_has_only_the_planned_expression_uses()
    {
        // 09-12: replaces the 09-11 "only the two grab deadline uses" rule.
        var body = MethodBody(Controller(), "private void ScheduleNext()");
        foreach (var token in new[] { "ExpressionState", "Fidget" })
            body.Replace("UntilFidget", "").Contains(token, StringComparison.Ordinal).ShouldBeFalse(token);
        Count(body, "GrabClipDeadline").ShouldBe(2);
        Count(body, "UntilEmotionExpiry:").ShouldBe(3);          // default, dragging, pressed
        Count(body, "_expr.UntilEmotionExpiry(").ShouldBe(3);
        Count(body, "UntilClip:").ShouldBe(1);                    // default only
        Count(body, "UntilFidget:").ShouldBe(1);                  // default only
        Count(body, "_blend.").ShouldBe(2);
        Count(body.Replace("UntilEmotionExpiry", ""), "Emotion").ShouldBe(0);
    }

    [Fact]
    public void Render_loop_baseline_literals_are_unchanged()
    {
        var all = SourceFiles().ToList();
        CountIn(all, "new LoopHost(").ShouldBe(LoopHostConstructions);
        CountIn(all, "_loop.Schedule(").ShouldBe(LoopScheduleCalls);
        Count(Controller(), "new LoopHost(").ShouldBe(LoopHostConstructions);
        Count(Controller(), "_loop.Schedule(").ShouldBe(LoopScheduleCalls);
    }

    [Fact]
    public void Environment_reads_are_not_increased()
    {
        Count(Controller(), "Environment.GetEnvironmentVariable").ShouldBe(PetControllerEnvReads);
        CountIn(SourceFiles("DesktopPet.App"), "Environment.GetEnvironmentVariable").ShouldBe(AppEnvReads);
    }

    [Fact]
    public void No_force_emotion_switch_exists_in_src()
    {
        foreach (var f in SourceFiles())
            File.ReadAllText(f).Contains("DESKTOPPET_FORCE_EMOTION", StringComparison.Ordinal).ShouldBeFalse(f);
    }

    [Fact]
    public void Emote_and_bubble_key_member_lists_are_unchanged()
    {
        Enum.GetNames<Emote>().ShouldBe(new[] { "None", "Zz", "Hungry", "Heart", "Exclaim" });
        // BubbleKey list deliberately extended in Phase 10 plan 10-07 (D-15, D-25): three members appended at the end.
        Enum.GetNames<BubbleKey>().ShouldBe(new[] { "Hi", "Bye", "Stay", "Hungry", "Yum", "Sleepy", "WelcomeBack", "GoodMorning", "GoodNight", "LowBattery" });
    }

    [Fact]
    public void Controller_has_exactly_one_expression_state_field_and_construction()
    {
        var c = Controller();
        Regex.Matches(c, @"ExpressionState\s+_expr\b").Count.ShouldBe(1);
        Count(c, "new ExpressionState(").ShouldBe(1);
        Count(c, "static ExpressionState").ShouldBe(0);
    }

    [Fact]
    public void Setting_is_applied_live_in_ApplySettings()
    {
        var c = Controller();
        var apply = MethodBody(c, "public void ApplySettings(AppSettingsFile s)");
        apply.ShouldContain("_expr.SetEnabled(s.ExpressiveAnimations)");
        apply.ShouldContain("_agent.ExpressiveEnabled = s.ExpressiveAnimations");
        Regex.Matches(c, "ExpressiveAnimations").Count.ShouldBe(2); // only inside ApplySettings
        Regex.Matches(apply, "ExpressiveAnimations").Count.ShouldBe(2);
        Count(c, "ExpressiveEnabled =").ShouldBe(1);
    }

    [Fact]
    public void Blend_director_is_single_follows_the_setting_and_is_used_only_by_CurrentFrame_and_ScheduleNext()
    {
        var c = Controller();
        Regex.Matches(c, @"BlendDirector\s+_blend\b").Count.ShouldBe(1);
        Count(c, "new BlendDirector(").ShouldBe(1);
        MethodBody(c, "public void ApplySettings(AppSettingsFile s)").ShouldContain("_blend.SetEnabled(_expr.Enabled)");
        MethodBody(c, "private (string Anim, int Index, bool Mirror, AnimationFrame? Frame, HoldKind Hold) CurrentFrame()")
            .ShouldContain("_blend.Update(");
        Count(c, "_blend.Update(").ShouldBe(1);
        Count(c, "_blend.").ShouldBe(5); // Enabled, Update, SetEnabled, UntilClip, UntilFidget
        Count(c, "static BlendDirector").ShouldBe(0);
    }

    [Fact]
    public void Bias_and_duration_scale_pass_through_the_expression_state()
    {
        var c = Controller();
        var calls = Regex.Matches(c, @"_agent\.SetBias\([^;]*;").Select(m => m.Value).ToList();
        calls.Count.ShouldBe(2);
        foreach (var call in calls) call.ShouldContain("_expr.Bias(");
        Count(c, "_activity.Apply(_rawBias)").ShouldBe(0);
        var scales = Regex.Matches(c, @"_agent\.SetDurationScale\([^;]*;").Select(m => m.Value).ToList();
        scales.Count.ShouldBe(2);
        foreach (var call in scales) call.ShouldContain("_expr.IdleScale(");
    }

    [Fact]
    public void Controller_feeds_the_emotion_notes_and_resolves_variants()
    {
        var c = Controller();
        foreach (var token in new[]
        {
            "_expr.Step(", "_expr.NotePetted()", "_expr.NoteAnnoyed()", "_expr.NoteEatCompleted()", "_expr.NotePlayArrived()",
            "_expr.NoteHover()", "_expr.NoteLook(", "_expr.NoteAwayEntered(", "_expr.NoteAwayExited(", "_expr.NoteLanding(",
            "_expr.Resolve(", "_expr.BaseFor(",
        })
            c.ShouldContain(token);
        Regex.Matches(c, @"_expr\.").Count.ShouldBeGreaterThanOrEqualTo(14);
    }

    [Fact]
    public void Expression_code_adds_no_prank_or_native_cursor_tokens()
    {
        foreach (var line in Controller().Split('\n').Where(l => l.Contains("_expr.", StringComparison.Ordinal)))
            foreach (var forbidden in new[] { "PrankGate", "PrankVerification", "SetCursorPos", "SetWindowPos" })
                line.Contains(forbidden, StringComparison.Ordinal).ShouldBeFalse(line);
    }

    [Fact]
    public void Core_expression_state_is_free_of_clock_and_os_types()
    {
        var s = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Core", "Expression", "ExpressionState.cs"));
        foreach (var token in new[] { "DateTime", "Stopwatch", "Environment.", "Avalonia", "DllImport", "private static ", "public static " })
            s.Contains(token, StringComparison.Ordinal).ShouldBeFalse(token);
    }
}
