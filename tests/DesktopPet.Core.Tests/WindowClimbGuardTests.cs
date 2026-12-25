using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0029 wiring guards: token presence and order over the App and Core sources.</summary>
public class WindowClimbGuardTests
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([PetSources.FindRepoRoot(), "src", .. parts]));

    [Fact]
    public void The_surface_refresh_feeds_the_window_sides_to_climbers_only_and_revalidates()
    {
        var source = Read("DesktopPet.App", "PetInstance.Presentation.cs");
        var refresh = source.IndexOf("internal void RefreshPetSurfaces()", StringComparison.Ordinal);
        var guarded = source.IndexOf("if (_agent.CanWindowClimb) { _agent.SetWindowEdges(WindowEdges.Compute(_facts)); _agent.RevalidateWindowClimb(); }", StringComparison.Ordinal);
        guarded.ShouldBeGreaterThan(refresh);
    }

    [Fact]
    public void The_start_of_a_climb_is_chosen_where_a_flight_is_and_never_for_a_forced_plan()
    {
        Read("DesktopPet.Core", "PetAgent.cs").ShouldContain(
            "if (plan.Kind == Behavior.Walk && forced is null && (TryBeginFlight() || TryBeginWindowClimb())) return;");
    }

    [Fact]
    public void Eligibility_is_checked_before_any_random_draw()
    {
        var body = Read("DesktopPet.Core", "PetAgent.WindowClimb.cs");
        var start = body.IndexOf("private bool TryBeginWindowClimb()", StringComparison.Ordinal);
        var rng = body.IndexOf("_rng.", start, StringComparison.Ordinal);
        foreach (var gate in new[] { "CanWindowClimb", "FreeRoaming", "FlightsAllowed", "ReachWindows", "_settled", "_restOnly", "_frozen",
                     "SupportSurfaceId is not null", "_nextWindowClimbAt", "Activity != PetActivity.None", "_toyStage", "InCursorPrank", "WindowRestTakenByOthers" })
        {
            var at = body.IndexOf(gate, start, StringComparison.Ordinal);
            at.ShouldBeGreaterThan(start, gate);
            at.ShouldBeLessThan(rng, gate);
        }
    }

    [Fact]
    public void The_climb_adds_no_timer_clock_poll_or_window_enumeration()
    {
        foreach (var file in new[] { "PetAgent.WindowClimb.cs", "WindowEdges.cs" })
        {
            var text = Read("DesktopPet.Core", file);
            foreach (var token in new[] { "Timer", "DateTime", "Stopwatch", "Task.", "Thread", "Environment.", "Enum" + "Windows", "DllImport" })
                text.ShouldNotContain(token, Case.Sensitive, file + ": " + token);
        }
    }

    [Fact]
    public void The_phase_is_listed_where_the_flight_phases_are()
    {
        var agent = Read("DesktopPet.Core", "PetAgent.cs");
        agent.ShouldContain("or AgentPhase.FlyUp or AgentPhase.GlideDown or AgentPhase.WindowClimb;"); // IsMoving
        agent.ShouldContain("or AgentPhase.FlyUp or AgentPhase.GlideDown or AgentPhase.WindowClimb);"); // SaveRequested
        agent.ShouldContain("Phase is AgentPhase.FlyUp or AgentPhase.GlideDown or AgentPhase.WindowClimb) return;"); // Cancel
        agent.ShouldContain("case AgentPhase.WindowClimb: TickWindowClimb(r); break;");
        agent.ShouldContain("_wc = null; // and a window climb (ADR 0029)");
        Read("DesktopPet.App", "PetController.PetPlay.cs").ShouldContain("&& !a.Perched && !a.WindowClimbing");
        Read("DesktopPet.Core", "PetAgent.Flight.cs").ShouldContain("if (Phase == AgentPhase.WindowClimb) return _wc?.Spot;");
    }

    [Fact]
    public void Window_tops_still_offer_no_wall()
    {
        Read("DesktopPet.Core", "PetAgent.cs").ShouldContain("never offer a climb while standing on a window top");
    }

    [Fact]
    public void The_climb_top_clip_falls_back_to_the_climb_clip_then_idle()
    {
        var withTop = Pack("idle", "climb", "climb_top");
        var withClimb = Pack("idle", "climb");
        var bare = Pack("idle");
        DesktopPet.Core.Packs.AnimationChains.For(withTop, "climb_top").Animation.ShouldBe("climb_top");
        DesktopPet.Core.Packs.AnimationChains.For(withClimb, "climb_top").Animation.ShouldBe("climb");
        DesktopPet.Core.Packs.AnimationChains.For(bare, "climb_top").Animation.ShouldBe("idle");
    }

    private static DesktopPet.Core.Packs.LoadedPack Pack(params string[] names)
    {
        var anims = names.ToDictionary(n => n, n => new DesktopPet.Core.Packs.AnimationDef(n + ".png", 8));
        return new DesktopPet.Core.Packs.LoadedPack("dir", "p", new DesktopPet.Core.Packs.PackManifest(1, 64, 64, anims), false, new Dictionary<string, int>());
    }
}
