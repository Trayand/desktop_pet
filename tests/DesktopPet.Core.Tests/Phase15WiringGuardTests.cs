using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 15-03 source guards over PetController.cs: the climbing-chase glue (cursor Y, Calm gate, chasing flag, occluder feed)
/// as raw-text counts and ordering. Token presence and counts only.
/// </summary>
public class Phase15WiringGuardTests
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

    private const string PollSig = "private void PollInput(TimeSpan now)";
    private const string RefreshSig = "private void RefreshSurfaces()";
    private const string PetRefreshSig = "internal void RefreshPetSurfaces()";
    private const string FeedLine = "_agent.SetOccluders(PrankOccluders());";

    [Fact]
    public void PollInput_passes_AllowAbove_Chasing_ClimbChasing_and_the_above_target()
    {
        var poll = MethodBody(Controller(), PollSig);
        poll.ShouldContain("AllowAbove: _activityLevel != ActivityLevel.Calm");
        poll.ShouldContain("Chasing: _agent.IsChasing");
        poll.ShouldContain("ClimbChasing: _agent.IsClimbChase");
        poll.ShouldContain("decision.ChaseAbove");
        poll.ShouldContain("new CursorTarget(cur.X, true");
        var early = poll.IndexOf("if (!_cursorPolling)", StringComparison.Ordinal);
        var eval = poll.IndexOf("_follow.Evaluate(", StringComparison.Ordinal);
        var last = poll.LastIndexOf("_agent.SetCursor(", StringComparison.Ordinal);
        eval.ShouldBeGreaterThan(early);
        eval.ShouldBeLessThan(last);
        poll.IndexOf("FeedFeel(", StringComparison.Ordinal).ShouldBeLessThan(early);
    }

    [Fact]
    public void Occluder_feed_is_single_and_placed_after_the_hidden_return()
    {
        var src = Controller();
        // D-33 (plan 11-09): coordinator body, then the per-pet body that owns the occluder feed.
        var coord = MethodBody(src, RefreshSig);
        coord.ShouldNotContain("_agent.SetOccluders(");
        var evalAt = coord.IndexOf("EvaluateFullscreen();", StringComparison.Ordinal);
        var reactAt = coord.IndexOf("FeedWindowReaction();", StringComparison.Ordinal);
        var callAt = coord.IndexOf("RefreshPetSurfaces()", StringComparison.Ordinal);
        evalAt.ShouldBeGreaterThanOrEqualTo(0);
        evalAt.ShouldBeLessThan(reactAt);
        reactAt.ShouldBeLessThan(callAt);
        var body = MethodBody(src, PetRefreshSig);
        Count(body, FeedLine).ShouldBe(1);
        Count(src, "_agent.SetOccluders(").ShouldBe(1);
        var hidden = body.IndexOf("if (_vis.IsHidden) return;", StringComparison.Ordinal);
        var feed = body.IndexOf(FeedLine, StringComparison.Ordinal);
        var top = body.IndexOf("SurfaceGeometry.TopSegments(", StringComparison.Ordinal);
        hidden.ShouldBeGreaterThanOrEqualTo(0);
        feed.ShouldBeGreaterThan(hidden);
        feed.ShouldBeLessThan(top);
        var line = src.Split('\n').Single(l => l.Contains("_agent.SetOccluders("));
        foreach (var banned in new[] { "LocalLog", "Write(", "$\"", "Title" }) line.ShouldNotContain(banned);

        var appDir = Path.Combine(FindRepoRoot(), "src", "DesktopPet.App");
        foreach (var f in Directory.EnumerateFiles(appDir, "*.cs", SearchOption.AllDirectories))
        {
            if (PetSources.IsControllerFile(Path.GetFileName(f))) continue;
            var t = File.ReadAllText(f);
            t.ShouldNotContain("_agent.SetOccluders(", Case.Sensitive, f);
            t.ShouldNotContain("ChaseAbove", Case.Sensitive, f);
            t.ShouldNotContain("AllowAbove", Case.Sensitive, f);
        }
    }

    [Fact]
    public void PrankOccluders_body_shape_is_unchanged()
    {
        var body = MethodBody(Controller(), "private IReadOnlyList<PxRect> PrankOccluders()");
        body.ShouldContain("IsOccluder(f)");
        body.ShouldContain("f.Frame");
        foreach (var banned in new[] { "Title", "ProcessName", "ToString" }) body.ShouldNotContain(banned);
    }

    [Fact]
    public void Raw_counts_stay_pinned()
    {
        var src = Controller();
        var pins = new (string Token, int Count)[]
        {
            ("_agent.SetOccluders(", 1), ("PrankOccluders", 3), ("WindowSurfaceFilter.IsOccluder(", 2), ("_agent.IsClimbChase", 1),
            ("new CursorInputs(", 1), ("_follow.Evaluate(", 1), ("new CursorTarget(", 1), ("_agent.SetCursor(", 3), ("cur.Y", 1),
            ("FullscreenNow(", 4), ("_fsGate.IsHidden", 5), ("IdleProbe.CursorPos(", 1), ("IdleProbe.TryGetIdleMs(", 2),
            ("UpdateIconPlay(", 3), ("FeedFeel(", 2), ("new LoopHost(", 1), ("_loop.Schedule(", 4), ("ShowReaction(", 5),
            ("_blend.", 5), ("ExpressiveAnimations", 2), ("DateTimeOffset.Now", 1), ("Environment.GetEnvironmentVariable", 4),
        };
        foreach (var (token, count) in pins) Count(src, token).ShouldBe(count, token);
    }

    [Fact]
    public void Cursor_Y_is_used_once_and_never_stored_or_logged()
    {
        var src = Controller();
        var lines = src.Split('\n');
        var curY = lines.Where(l => l.Contains("cur.Y")).ToList();
        curY.Count.ShouldBe(1);
        foreach (var banned in new[] { "LocalLog", "Write(", "$\"", "ToString", "Format" }) curY[0].ShouldNotContain(banned);
        var poll = MethodBody(src, PollSig);
        foreach (var l in lines.Where(l => l.Contains("ChaseAbove") || l.Contains("cur.Y")))
            poll.ShouldContain(l.Trim());
        lines.Where(l => l.Contains("CursorTarget") && Regex.IsMatch(l, @"^\s*(private|public|internal|protected)")).ShouldBeEmpty();
    }

    [Fact]
    public void PollInput_has_no_fullscreen_read_and_hidden_return_comes_first()
    {
        var poll = MethodBody(Controller(), PollSig);
        poll.ShouldNotContain("FullscreenNow(");
        poll.ShouldNotContain("_fsGate");
        var hidden = poll.IndexOf("_vis.IsHidden", StringComparison.Ordinal);
        hidden.ShouldBeGreaterThanOrEqualTo(0);
        foreach (var later in new[] { "IdleProbe.TryGetIdleMs(", "_away.Update(", "IdleProbe.CursorPos(", "_follow.Evaluate(" })
            poll.IndexOf(later, StringComparison.Ordinal).ShouldBeGreaterThan(hidden, later);
    }

    [Fact]
    public void CursorFollow_stays_pure()
    {
        var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Core", "CursorFollow.cs"));
        foreach (var banned in new[] { "LocalLog", "DateTime", "Stopwatch", "Environment.", "Random.", "File." })
            text.ShouldNotContain(banned);
    }
}
