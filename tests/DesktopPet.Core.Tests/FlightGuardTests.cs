using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0023 wiring guards: token presence over the App and Core sources.</summary>
public class FlightGuardTests
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([PetSources.FindRepoRoot(), "src", .. parts]));

    private static string App(string file) => Read("DesktopPet.App", file);

    [Fact]
    public void The_surface_refresh_revalidates_the_flight()
    {
        var source = App("PetInstance.Presentation.cs");
        var refresh = source.IndexOf("internal void RefreshPetSurfaces()", StringComparison.Ordinal);
        source.IndexOf("_agent.RevalidateFlight();", StringComparison.Ordinal).ShouldBeGreaterThan(refresh);
    }

    [Fact]
    public void A_pet_paused_in_flight_is_not_drawn_in_its_idle_frame()
    {
        var input = App("PetInstance.Input.cs");
        input.ShouldContain("_agent.Phase is not (AgentPhase.FlyUp or AgentPhase.GlideDown)");
        input.ShouldContain("Show(anim, 0, mirror, TopLeft);");
        App("PetInstance.cs").ShouldContain("ShowPaused();");
        App("PetInstance.Presentation.cs").ShouldContain("if (_paused) ShowPaused(); else PresentView();");
    }

    [Fact]
    public void The_controller_holds_flights_back_for_toys_and_pranks_and_keeps_play_off_flying_pets()
    {
        var play = App("PetController.PetPlay.cs");
        play.ShouldContain("p.Agent.FlightsAllowed = !ToysActive && !_prankInfo.NeedsFastTicks;");
        play.ShouldContain("AgentPhase.FlyUp or AgentPhase.GlideDown) && !a.Perched");
        App("PetController.WindowRest.cs").ShouldContain("q.Agent.PerchClaim");
    }

    [Fact]
    public void The_flight_log_line_carries_no_window_id_or_position()
    {
        App("PetInstance.cs").ShouldContain("LocalLog.Default.Write(\"INFO\", \"flight\")");
        foreach (var file in new[] { "PetAgent.Flight.cs", "PetSimulation.Flight.cs" })
            Read("DesktopPet.Core", file).ShouldNotContain("LocalLog");
    }

    [Theory]
    [InlineData("PetAgent.Flight.cs")]
    [InlineData("PetSimulation.Flight.cs")]
    public void The_flight_files_add_no_timer_clock_or_environment_read(string file)
    {
        var source = Read("DesktopPet.Core", file);
        foreach (var token in new[] { "Timer", "DateTime", "Stopwatch", "Task.Delay", "Environment." })
            source.ShouldNotContain(token);
    }
}
