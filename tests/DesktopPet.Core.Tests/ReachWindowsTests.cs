using System.Text.Json;
using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0026: the "Pets go up onto windows" switch: the setting, its Settings checkbox, and what the agent does with it off.</summary>
public class ReachWindowsTests
{
    private const double Dt = 0.016;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);
    private static readonly SurfaceSegment Top = new(11, 500, 1100, 500);

    private static AppSettingsFile Load(string json) => JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!;

    private static string Src(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { PetSources.FindRepoRoot() }.Concat(parts).ToArray()));

    // ---- setting ----

    [Fact]
    public void Setting_is_on_by_default_and_when_missing()
    {
        AppSettingsFile.Defaults.ReachWindows.ShouldBeTrue();
        Load("{\"schemaVersion\":2}").ReachWindows.ShouldBeTrue();
        SettingsMigration.Normalize(Load("{\"schemaVersion\":1}")).ReachWindows.ShouldBeTrue();
    }

    [Theory]
    [InlineData("\"no\"")]
    [InlineData("0")]
    [InlineData("null")]
    [InlineData("{\"a\":1}")]
    [InlineData("[false]")]
    public void An_unreadable_value_reads_as_on_and_the_rest_of_the_file_still_loads(string value)
    {
        var f = Load("{\"schemaVersion\":2,\"reachWindows\":" + value + ",\"chase\":false}");
        f.ReachWindows.ShouldBeTrue();
        f.Chase.ShouldBeFalse();
    }

    [Fact]
    public void Off_round_trips_as_a_plain_camelCase_bool()
    {
        var f = Load("{\"schemaVersion\":2,\"reachWindows\":false}");
        f.ReachWindows.ShouldBeFalse();
        SettingsMigration.Normalize(f).ReachWindows.ShouldBeFalse();
        var json = JsonSerializer.Serialize(f, DesktopPetJsonContext.Default.AppSettingsFile);
        Regex.IsMatch(json, "\"reachWindows\":\\s*false").ShouldBeTrue();
        Load(json).ReachWindows.ShouldBeFalse();
    }

    // ---- UI and wiring guards ----

    [Fact]
    public void Checkbox_is_on_the_behavior_tab_with_an_accessible_name_and_is_wired_live()
    {
        var a = Src("src", "DesktopPet.App", "SettingsWindow.axaml");
        Regex.Matches(a, "x:Name=\"ReachWindowsCheck\"").Count.ShouldBe(1);
        a.ShouldContain("<CheckBox x:Name=\"ReachWindowsCheck\" Content=\"Pets go up onto windows\" AutomationProperties.Name=\"Pets go up onto windows\" />");
        var box = a.IndexOf("x:Name=\"ReachWindowsCheck\"", StringComparison.Ordinal);
        box.ShouldBeGreaterThan(a.IndexOf("<TabItem Header=\"Behavior\">", StringComparison.Ordinal));
        box.ShouldBeLessThan(a.IndexOf("<TabItem Header=\"Reactions\">", StringComparison.Ordinal));

        var c = Src("src", "DesktopPet.App", "SettingsWindow.axaml.cs");
        c.ShouldContain("FindControl<CheckBox>(\"ReachWindowsCheck\")");
        c.ShouldContain("Apply(s => s with { ReachWindows = _reachWindows.IsChecked == true })");
        c.ShouldContain("_reachWindows.IsChecked = c.ReachWindows;");

        Src("src", "DesktopPet.App", "PetController.cs").ShouldContain("_reachWindows = s.ReachWindows;");
        Src("src", "DesktopPet.App", "PetController.PetPlay.cs").ShouldContain("p.Agent.ReachWindows = _reachWindows;");
    }

    // ---- agent ----

    private static BehaviorPlan Idle(double s = 5) => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(s));
    private static BehaviorPlan Walk(int dir) => new(Behavior.Walk, dir, 30, TimeSpan.FromSeconds(1));

    private static (PetAgent A, PetSimulation S) Flyer(HouseGuest species = HouseGuest.Owl, int seed = 3)
    {
        var (a, s) = PetAgentTests.Make(TestLayouts.Wg(Area).WithSurfaces(new[] { Top }), seed, 800, 1032);
        a.SetSpecies(SpeciesTraits.For(species, 12));
        a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
        a.PlanOverride = _ => Idle();
        a.Reset();
        return (a, s);
    }

    private static bool Until(PetAgent a, Func<bool> done, double seconds)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            if (done()) return true;
            a.Tick(Dt);
        }
        return done();
    }

    private static Func<SelectionContext, BehaviorPlan> Pacing()
    {
        var dir = 1;
        return _ =>
        {
            dir = -dir;
            return Walk(dir);
        };
    }

    private static void TakeOff(PetAgent a)
    {
        a.PlanOverride = Pacing();
        Until(a, () => a.Phase == AgentPhase.FlyUp, 400).ShouldBeTrue();
        a.PlanOverride = _ => Idle();
    }

    [Fact]
    public void The_agent_property_is_on_by_default_and_a_flyer_flies_with_the_same_seed()
    {
        var (a, _) = Flyer();
        a.ReachWindows.ShouldBeTrue();
        a.PlanOverride = Pacing();
        Until(a, () => a.Phase == AgentPhase.FlyUp, 400).ShouldBeTrue();
    }

    [Theory]
    [InlineData(HouseGuest.Owl)]
    [InlineData(HouseGuest.Dragon)]
    [InlineData(HouseGuest.Duck)]
    [InlineData(HouseGuest.Goose)]
    public void Off_no_flight_starts_over_many_ticks(HouseGuest species)
    {
        var (a, s) = Flyer(species);
        a.ReachWindows = false;
        a.PlanOverride = Pacing();
        for (var i = 0; i < 60000; i++)
        {
            a.Tick(Dt);
            a.Phase.ShouldNotBe(AgentPhase.FlyUp);
            a.Phase.ShouldNotBe(AgentPhase.GlideDown);
        }
        a.PerchCount.ShouldBe(0);
        s.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void Off_in_the_middle_of_a_flight_turns_it_into_a_glide_down()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        Until(a, () => s.FeetY < 900, 5).ShouldBeTrue();
        a.ReachWindows = false;
        Until(a, () => a.Phase != AgentPhase.FlyUp, 1).ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.GlideDown);
        a.PerchClaim.ShouldBeNull();
        Until(a, () => a.Phase == AgentPhase.Stunned, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
        a.Perched.ShouldBeFalse();
        a.PerchCount.ShouldBe(0);
    }

    [Fact]
    public void Off_while_perched_the_pet_glides_down_at_its_next_choice()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        Until(a, () => a.Perched, 20).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
        a.ReachWindows = false;
        var started = a.Now.TotalSeconds;
        Until(a, () => a.Phase == AgentPhase.GlideDown, PetAgent.PerchMaxSeconds + 10).ShouldBeTrue();
        (a.Now.TotalSeconds - started).ShouldBeLessThan(PetAgent.PerchMaxSeconds);
        Until(a, () => a.Phase == AgentPhase.Stunned, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void On_a_perched_pet_stays_until_its_time_is_up()
    {
        var (a, _) = Flyer();
        TakeOff(a);
        Until(a, () => a.Perched, 20).ShouldBeTrue();
        a.ReachWindows = true;
        Until(a, () => a.Phase == AgentPhase.GlideDown, PetAgent.PerchMinSeconds - 2).ShouldBeFalse();
        a.Perched.ShouldBeTrue();
    }

    [Fact]
    public void Letting_go_of_a_flyer_still_glides_with_the_switch_off()
    {
        var (a, s) = Flyer();
        a.ReachWindows = false;
        a.Hold();
        s.Place(300, 700);
        a.Release(0, 0, false);
        Until(a, () => a.Phase == AgentPhase.GlideDown, 2).ShouldBeTrue();
    }

    [Theory]
    [InlineData(HouseGuest.Dog)]
    [InlineData(HouseGuest.Fox)]
    [InlineData(HouseGuest.Cat)]
    [InlineData(HouseGuest.Other)]
    public void A_non_flyers_seeded_run_is_the_same_with_the_switch_on_or_off(HouseGuest species)
    {
        List<(AgentPhase, double, double)> Run(bool on)
        {
            var (a, s) = PetAgentTests.Make(TestLayouts.Wg(Area).WithSurfaces(new[] { Top }), 5);
            a.SetSpecies(SpeciesTraits.For(species, 12));
            a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
            a.ReachWindows = on;
            var seen = new List<(AgentPhase, double, double)>();
            for (var i = 0; i < 40000; i++)
            {
                a.Tick(Dt);
                seen.Add((a.Phase, s.Cx, s.FeetY));
            }
            return seen;
        }

        Run(true).ShouldBe(Run(false));
    }
}
