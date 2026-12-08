using System.Reflection;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>09-11 source guards over PetController.cs: grab wiring (LIFE-03), the OFF path stays Phase 8, edit scope pinned.</summary>
public class GrabWiringGuardTests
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

    [Fact]
    public void RenderHeld_uses_grab_state_and_keeps_the_phase8_off_line()
    {
        var body = MethodBody(Controller(), "private void RenderHeld()");
        body.ShouldContain("GrabState.Action");
        body.ShouldContain("ResolveHeld");
        body.ShouldContain("_expr.Enabled");
        body.ShouldContain("AnimationChains.For(_pack, burst ? \"struggle\" : \"held\")");
        // The OFF branch of the conditional is the literal Phase 8 expression.
        Regex.IsMatch(body, @":\s*AnimationChains\.For\(_pack, burst \? ""struggle"" : ""held""\);").ShouldBeTrue();
    }

    [Fact]
    public void Struggle_schedule_is_untouched_in_the_hold_path()
    {
        var c = Controller();
        foreach (var token in new[] { "_struggle.Begin()", "_struggle.Update(_heldWatch.Elapsed)", "_struggle.JitterOffsetArt(", "_struggle.MirrorFlipped(", "_struggle.UntilNextChange(_heldWatch.Elapsed)" })
            Count(c, token).ShouldBe(1, token);
    }

    [Fact]
    public void Hold_and_throw_notes_are_wired()
    {
        var c = Controller();
        MethodBody(c, "private void StepHeld()").ShouldContain("_expr.NoteHeld(true");
        Count(c, "_expr.NoteHeld(false").ShouldBeGreaterThanOrEqualTo(2);
        Count(c, "_expr.NoteThrownLanded()").ShouldBe(1);
        c.ShouldContain("AgentPhase.Stunned");
    }

    [Fact]
    public void Dragging_and_pressed_branches_use_the_grab_deadline_only_when_expressive_and_not_paused()
    {
        var body = MethodBody(Controller(), "private void ScheduleNext()");
        Count(body, "_expr.Enabled && !_paused ? GrabClipDeadline() : null").ShouldBe(2);
    }

    [Fact]
    public void GrabClipDeadline_requires_a_hold_and_a_multi_frame_clip()
    {
        var body = MethodBody(Controller(), "private TimeSpan? GrabClipDeadline()");
        body.ShouldContain("_dragging");
        body.ShouldContain("HoldKind.None");
        body.ShouldContain("count > 1");
        body.ShouldContain("ResolveHeld");
    }

    [Fact]
    public void Loop_literals_are_unchanged()
    {
        var c = Controller();
        Count(c, "new LoopHost(").ShouldBe(1);
        Count(c, "_loop.Schedule(").ShouldBe(4);
    }

    [Fact]
    public void LoopInputs_has_the_phase8_fields_followed_by_exactly_the_three_09_12_deadlines_and_the_10_11_boundary()
    {
        // Plan 10-11 deliberately appended UntilReactionBoundary as the last optional field (D-20).
        var names = typeof(LoopInputs).GetConstructors().Single().GetParameters().Select(p => p.Name).ToArray();
        names.ShouldBe(new[]
        {
            "Moving", "UntilFrameChange", "UntilBehaviourEnd", "UntilRevalidatePass", "UntilStruggleChange", "DiagnosticsOn",
            "SystemPaused", "UntilCursorPoll", "UntilInputCheck", "UntilNeedsSave", "UntilEffectEnd", "UntilIconPlay", "UntilPrankDue",
            "UntilClip", "UntilFidget", "UntilEmotionExpiry",
            "UntilReactionBoundary",
        });
    }
}
