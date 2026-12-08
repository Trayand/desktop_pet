using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Plan 11-09 (D-13, D-25): fullscreen is decided per pet by its anchor monitor; the set is computed once per tick.</summary>
public sealed class FullscreenPerPetTests
{
    private static readonly PxRect M0 = new(0, 0, 1920, 1080);
    private static readonly PxRect M1 = new(1920, 0, 3840, 1080);

    private static MonitorInfo Mon(int i, PxRect b) => new(i, b, b, 96, i == 0);

    private static WindowFacts Win(PxRect r) => new(1, r, r, true, false, false, false, false, WindowShellKind.None, false);

    private static readonly IReadOnlyList<MonitorInfo> Monitors = [Mon(0, M0), Mon(1, M1)];

    [Fact]
    public void Only_the_pet_on_the_fullscreen_monitor_hides()
    {
        var set = FullscreenPolicy.FullscreenMonitors(Monitors, [Win(M0)]);
        FullscreenPolicy.ShouldHide(set, 0, FullscreenScope.ThisMonitor).ShouldBeTrue();
        FullscreenPolicy.ShouldHide(set, 1, FullscreenScope.ThisMonitor).ShouldBeFalse();
    }

    [Fact]
    public void With_no_fullscreen_window_nobody_hides()
    {
        var set = FullscreenPolicy.FullscreenMonitors(Monitors, [Win(new PxRect(100, 100, 900, 700))]);
        set.ShouldBeEmpty();
        FullscreenPolicy.ShouldHide(set, 0, FullscreenScope.ThisMonitor).ShouldBeFalse();
        FullscreenPolicy.ShouldHide(set, 1, FullscreenScope.ThisMonitor).ShouldBeFalse();
    }

    [Fact]
    public void The_monitor_set_is_computed_once_and_the_decision_sits_in_a_loop_over_the_pets()
    {
        var u = PetSources.Controller();
        Count(u, "FullscreenPolicy.FullscreenMonitors(").ShouldBe(1);
        var at = u.IndexOf("private void EvaluateFullscreen()", StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0);
        var body = u.Substring(at, u.IndexOf("public bool IsConcealed", at, StringComparison.Ordinal) - at);
        Count(body, "FullscreenPolicy.ShouldHide(").ShouldBe(1);
        var loop = body.IndexOf("_pets.Count", StringComparison.Ordinal);
        loop.ShouldBeGreaterThanOrEqualTo(0);
        body.IndexOf("FullscreenPolicy.ShouldHide(", StringComparison.Ordinal).ShouldBeGreaterThan(body.IndexOf("for (var i = 0; i < _pets.Count; i++)", loop, StringComparison.Ordinal));
        body.ShouldContain("p._fsGate.Update(shouldHide)");
    }

    [Fact]
    public void Each_pet_owns_its_gate_and_visibility_and_the_controller_declares_neither()
    {
        var dir = Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App");
        var controller = File.ReadAllText(Path.Combine(dir, "PetController.cs"));
        controller.ShouldNotContain("FullscreenGate _fsGate");
        controller.ShouldNotContain("PetVisibility _vis");
        controller.ShouldNotContain("new FullscreenGate(");
        controller.ShouldNotContain("new PetVisibility(");
        var instance = string.Concat(Directory.EnumerateFiles(dir, "PetInstance*.cs").Select(File.ReadAllText));
        instance.ShouldContain("FullscreenGate _fsGate = new()");
        instance.ShouldContain("PetVisibility _vis = new()");
        instance.ShouldNotContain("_host.HostVis");
        instance.ShouldNotContain("_host.HostFsGate");
    }

    [Fact]
    public void Coordinator_level_hidden_reads_keep_the_pinned_substrings()
    {
        var u = PetSources.Controller();
        u.ShouldContain("Hidden: _pets.All(p => p._vis.IsHidden)");
        u.ShouldContain("PanicLatched: _pets.Any(p => p._vis.IsPanicLatched)");
        var lines = u.Split('\n').Where(l => l.Contains("_fsGate.IsHidden") && !l.TrimStart().StartsWith("//")).ToList();
        lines.Count.ShouldBe(5);
        foreach (var l in lines) l.ShouldContain("fullscreen-only");
    }

    [Fact]
    public void RefreshSurfaces_is_split_into_a_coordinator_and_a_per_pet_method()
    {
        var u = PetSources.Controller();
        Count(u, "private void RefreshSurfaces()").ShouldBe(1);
        Count(u, "internal void RefreshPetSurfaces()").ShouldBe(1);
        u.ShouldNotContain("private Action RefreshSurfaces");
        Body(u, "private void Revalidate(WorldEvent reason)").ShouldContain("RefreshSurfaces()");

        var coord = Body(u, "private void RefreshSurfaces()");
        coord.ShouldNotContain("SetOccluders");
        Count(coord, "WindowSurfaces.Enumerate()").ShouldBe(1);
        var enumerate = coord.IndexOf("WindowSurfaces.Enumerate()", StringComparison.Ordinal);
        var fs = coord.IndexOf("EvaluateFullscreen();", StringComparison.Ordinal);
        var feed = coord.IndexOf("FeedWindowReaction();", StringComparison.Ordinal);
        var call = coord.IndexOf("RefreshPetSurfaces()", StringComparison.Ordinal);
        Count(coord, "EvaluateFullscreen();").ShouldBe(1);
        Count(coord, "FeedWindowReaction();").ShouldBe(1);
        enumerate.ShouldBeLessThan(fs);
        fs.ShouldBeLessThan(feed);
        feed.ShouldBeLessThan(call);
        coord.ShouldContain("foreach (var p in _pets)");

        var pet = Body(u, "internal void RefreshPetSurfaces()");
        var hidden = pet.IndexOf("if (_vis.IsHidden) return;", StringComparison.Ordinal);
        var occ = pet.IndexOf("_agent.SetOccluders(PrankOccluders());", StringComparison.Ordinal);
        var top = pet.IndexOf("SurfaceGeometry.TopSegments(", StringComparison.Ordinal);
        hidden.ShouldBeGreaterThanOrEqualTo(0);
        occ.ShouldBeGreaterThan(hidden);
        top.ShouldBeGreaterThan(occ);
        pet.ShouldNotContain("FeedWindowReaction(");
        pet.ShouldNotContain("EvaluateFullscreen(");

        Count(u, "_agent.SetOccluders(").ShouldBe(1);
        Count(u, "PrankOccluders()").ShouldBe(3);
        Count(u, "FullscreenNow(").ShouldBe(4);
        var gate = u.Split('\n').Where(l => l.Contains("_fsGate.IsHidden") && !l.TrimStart().StartsWith("//")).ToList();
        gate.Count.ShouldBe(5);
        foreach (var l in gate) l.ShouldContain("fullscreen-only");
    }

    private static string Body(string source, string signature)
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

    private static int Count(string text, string token)
    {
        var n = 0;
        for (var at = text.IndexOf(token, StringComparison.Ordinal); at >= 0; at = text.IndexOf(token, at + token.Length, StringComparison.Ordinal)) n++;
        return n;
    }
}
