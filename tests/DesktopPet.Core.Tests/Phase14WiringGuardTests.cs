using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 14-03 source guards over PetController.cs: single call sites, pinned counts and the Core purity of the Phase 14
/// decision types. Token presence and counts only (literals measured 2026-12-06 against the then-current src).
/// </summary>
public class Phase14WiringGuardTests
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

    private static string CoreFile(string name) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Core", name));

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

    private const string PollSig = "private void PollInput(TimeSpan now)";
    private const string ExitSig = "private void OnAwayExited(TimeSpan now)";
    private const string FeedSig = "private void FeedFeel(";

    [Fact]
    public void FullscreenNow_is_defined_once_on_a_marked_line_and_called_three_times()
    {
        var src = Controller();
        Count(src, "FullscreenNow(").ShouldBe(4);
        var def = src.Split('\n').Single(l => l.Contains("bool FullscreenNow()"));
        def.ShouldContain("fullscreen-only");
        def.ShouldContain("_fsGate.IsHidden");
        MethodBody(src, FeedSig).ShouldNotContain("_fsGate.IsHidden");
        MethodBody(src, ExitSig).ShouldNotContain("_fsGate.IsHidden");
        Count(MethodBody(src, FeedSig), "FullscreenNow(").ShouldBe(2);
        Count(MethodBody(src, ExitSig), "FullscreenNow(").ShouldBe(1);
    }

    [Fact]
    public void Single_fields_and_constructions()
    {
        var src = Controller();
        foreach (var (field, ctor) in new[]
                 {
                     ("AwayReturn _awayReturn", "AwayReturn _awayReturn = new();"), ("IdleLadder _idleLadder", "IdleLadder _idleLadder = new();"),
                     ("LookPolicy _lookPolicy", "LookPolicy _lookPolicy = new();"), ("ChasePlay _chasePlay", "ChasePlay _chasePlay = new();"),
                 })
        {
            Count(src, field).ShouldBe(1, field);
            Count(src, ctor).ShouldBe(1, ctor);
        }
    }

    [Fact]
    public void FeedFeel_has_one_definition_and_one_call_inside_PollInput()
    {
        var src = Controller();
        Count(src, "FeedFeel(").ShouldBe(2);
        Count(MethodBody(src, PollSig), "FeedFeel(").ShouldBe(1);
        Count(src, "_awayReturn.OnReturn(").ShouldBe(1);
        Count(MethodBody(src, ExitSig), "_awayReturn.OnReturn(").ShouldBe(1);
        Count(src, "_awayReturn.Observe(").ShouldBe(1);
        Count(MethodBody(src, PollSig), "_awayReturn.Observe(").ShouldBe(1);
    }

    [Fact]
    public void PollInput_nap_threshold_and_feeder_placement()
    {
        var poll = MethodBody(Controller(), PollSig);
        poll.ShouldContain("_away.Update(idle,");
        poll.ShouldContain("_expr.Enabled ? IdleLadder.NapAfterMs(");
        poll.ShouldContain("AwayState.EnterAfterMs");
        var feed = poll.IndexOf("FeedFeel(", StringComparison.Ordinal);
        var early = poll.IndexOf("if (!_cursorPolling)", StringComparison.Ordinal);
        var hidden = poll.IndexOf("_vis.IsHidden", StringComparison.Ordinal);
        feed.ShouldBeGreaterThan(hidden);
        feed.ShouldBeLessThan(early);
        poll.IndexOf("_follow.Evaluate(", StringComparison.Ordinal).ShouldBeGreaterThan(early);
        poll.IndexOf("_agent.SetCursor(0, null)", StringComparison.Ordinal).ShouldBeGreaterThan(early);
    }

    [Fact]
    public void OnAwayExited_keeps_the_phase7_wake_and_adds_the_stretch()
    {
        var body = MethodBody(Controller(), ExitSig);
        body.ShouldContain("EndNap(");
        body.ShouldContain("ShowEmote(Emote.Exclaim");
        body.ShouldContain("ApplyNeedsMode()");
        body.ShouldContain("_nextInputCheckAt = now");
        body.ShouldContain("BubbleKey.WelcomeBack");
        Enum.GetNames<BubbleKey>().Length.ShouldBe(10);
    }

    [Fact]
    public void FeedFeel_body_rules()
    {
        var body = MethodBody(Controller(), FeedSig);
        var firstAgent = body.IndexOf("_agent.", StringComparison.Ordinal);
        var enabled = body.IndexOf("_expr.Enabled", StringComparison.Ordinal);
        enabled.ShouldBeGreaterThanOrEqualTo(0);
        enabled.ShouldBeLessThan(firstAgent);
        body.ShouldContain("AgentPhase.Resting");
        body.ShouldContain("PetActivity.None");
        body.ShouldContain("NeedsThresholds.Hungry");
        body.ShouldContain("NeedsThresholds.Tired");
        body.ShouldContain("NeedsThresholds.Sad");
        foreach (var banned in new[]
                 {
                     "LocalLog", "ShowReaction", "Environment.", "DateTimeOffset.Now", "new Random", "Random.Shared",
                     "GetCursorPos", "SetCursorPos", "_loop", "_blend", "Stopwatch", "Task.", "Timer",
                 })
            body.ShouldNotContain(banned);
    }

    [Fact]
    public void Probe_and_clock_reads_stay_pinned()
    {
        var src = Controller();
        Count(src, "IdleProbe.TryGetIdleMs(").ShouldBe(2);
        Count(src, "IdleProbe.CursorPos(").ShouldBe(1);
        Count(src, "DateTimeOffset.Now").ShouldBe(1);
        Count(src, "new LoopHost(").ShouldBe(1);
        Count(src, "_loop.Schedule(").ShouldBe(4);
        Count(src, "Environment.GetEnvironmentVariable").ShouldBe(4);
    }

    [Fact]
    public void Reaction_and_expression_counts_stay_pinned()
    {
        var src = Controller();
        Count(src, "ShowReaction(").ShouldBe(5);
        Count(src, "PollTimeReaction(").ShouldBe(3);
        Count(src, "_react.PollTime(").ShouldBe(1);
        Count(src, "new ReactionCoordinator(").ShouldBe(1);
        Count(src, "_blend.").ShouldBe(5);
        Count(src, "_agent.SetBias(").ShouldBe(2);
        Count(src, "_agent.SetDurationScale(").ShouldBe(2);
        Count(src, "ExpressiveAnimations").ShouldBe(2);
        Count(MethodBody(src, "private void ScheduleNext()"), "UntilEmotionExpiry:").ShouldBe(3);
    }

    [Theory]
    [InlineData("AwayReturn.cs")]
    [InlineData("IdleLadder.cs")]
    [InlineData("LookPolicy.cs")]
    [InlineData("ChasePlay.cs")]
    public void Core_decision_types_are_pure(string file)
    {
        var text = CoreFile(file);
        foreach (var banned in new[]
                 {
                     "DateTime", "Stopwatch", "Environment.", "Avalonia", "DllImport", "LocalLog", "Random", "File.",
                     "Console.", "BubbleKey",
                 })
            text.ShouldNotContain(banned);
        var staticField = new Regex(@"^\s*(public|private|internal|protected)?\s*static\s+(?!readonly\b)(?!class\b)[\w<>\[\]?,. ]+\s+\w+\s*(=|;)",
            RegexOptions.Multiline);
        foreach (Match m in staticField.Matches(text))
            m.Value.ShouldContain("readonly", Case.Sensitive, "mutable static field in " + file + ": " + m.Value.Trim());
    }
}
