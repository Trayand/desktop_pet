using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Plan 10-11 source guards (REACT-01, D-20): the time-of-day deadline lives in the DEFAULT branch of ScheduleNext only,
/// appears exactly once, and the poll that consumes a due boundary runs before any ScheduleNext in Tick (spin hazard).
/// Token presence and counts only. Replaces the earlier 'UntilReactionBoundary is absent' facts.
/// </summary>
public class ReactionBoundaryGuardTests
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

    private static string ScheduleBranch(string name)
    {
        var body = MethodBody(Controller(), "private void ScheduleNext()");
        var depth = 0;
        var headerStart = 0;
        var openAt = -1;
        var header = "";
        for (var i = 0; i < body.Length; i++)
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
    public void Boundary_named_argument_appears_exactly_once_in_the_whole_controller_and_in_ScheduleNext()
    {
        Count(Controller(), "UntilReactionBoundary:").ShouldBe(1);
        Count(MethodBody(Controller(), "private void ScheduleNext()"), "UntilReactionBoundary:").ShouldBe(1);
    }

    [Fact]
    public void Boundary_is_in_the_default_branch_with_the_coordinator_call()
    {
        var def = ScheduleBranch("default");
        Count(def, "UntilReactionBoundary:").ShouldBe(1);
        def.ShouldContain("_react.UntilReactionBoundary(ReactionNow(), _reactSettings, _vis.IsHidden, _paused)");
    }

    [Fact]
    public void The_other_seven_branches_carry_no_boundary_and_no_reaction_coordinator()
    {
        foreach (var name in BranchNames.Where(n => n != "default"))
        {
            var body = ScheduleBranch(name);
            body.ShouldNotContain("UntilReactionBoundary", customMessage: name);
            body.ShouldNotContain("_react", customMessage: name);
        }
        Count(MethodBody(Controller(), "private void ScheduleNext()"), "_react.").ShouldBe(1);
    }

    [Fact]
    public void Tick_polls_the_time_reaction_before_any_ScheduleNext_and_TickHidden_polls_it_too()
    {
        var tick = MethodBody(Controller(), "private void Tick()");
        var poll = tick.IndexOf("PollTimeReaction(", StringComparison.Ordinal);
        poll.ShouldBeGreaterThanOrEqualTo(0);
        var firstSchedule = tick.IndexOf("ScheduleNext(", StringComparison.Ordinal);
        if (firstSchedule >= 0) poll.ShouldBeLessThan(firstSchedule);
        var tickEffects = tick.IndexOf("TickEffects(", StringComparison.Ordinal);
        if (tickEffects >= 0) poll.ShouldBeLessThan(tickEffects);
        MethodBody(Controller(), "private void TickHidden()").ShouldContain("PollTimeReaction(");
    }

    [Fact]
    public void Loop_and_environment_literals_are_unchanged_by_the_boundary_deadline()
    {
        var c = Controller();
        Count(c, "new LoopHost(").ShouldBe(1);
        Count(c, "_loop.Schedule(").ShouldBe(4);
        Count(c, "Environment.GetEnvironmentVariable").ShouldBe(4);
        AppSources().Sum(f => Count(File.ReadAllText(f), "Environment.GetEnvironmentVariable")).ShouldBe(9);
        Count(c, "ExpressiveAnimations").ShouldBe(2);
        Count(c, "_agent.SetBias(").ShouldBe(2);
        Count(c, "_agent.SetDurationScale(").ShouldBe(2);
        Count(c, "_blend.").ShouldBe(5);
        c.Split('\n').Count(l => l.Contains("_blend.")).ShouldBe(4);
        Count(c, "DateTimeOffset.Now").ShouldBe(1);
        Count(c, "NotificationStateProbe.Read(").ShouldBe(3);
        Count(c, "new LoopInputs(").ShouldBe(8); // measured before plan 10-11; the new field reuses the default branch call
    }

    [Fact]
    public void The_boundary_line_is_a_pure_query_with_no_feed_call()
    {
        var line = ScheduleBranch("default").Split('\n').Single(l => l.Contains("UntilReactionBoundary:"));
        foreach (var t in new[] { "ShowReaction", "PollTime", "Log", "Report", "new Timer", "Thread" }) line.ShouldNotContain(t);
    }
}
