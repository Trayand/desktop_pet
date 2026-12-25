using DesktopPet.Core.Work;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0028: a flyer that cannot hop onto the top of the window you work in flies up and peeks from the top edge.</summary>
public class FlyerPeekTests
{
    private const double Dt = 0.016;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);
    private static readonly SurfaceSegment Top = new(11, 500, 1100, 500);
    private static readonly PropTarget TopSpot = new(800, 500, 11);

    private static WorldGeometry World(params SurfaceSegment[] tops) => TestLayouts.Wg(Area).WithSurfaces(tops);

    private static (PetAgent A, PetSimulation S) Pet(HouseGuest species = HouseGuest.Owl, WorldGeometry? world = null, int seed = 3)
    {
        var (a, s) = PetAgentTests.Make(world ?? World(Top), seed, 800, 1032);
        a.SetSpecies(SpeciesTraits.For(species, 12));
        a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
        a.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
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

    private static bool Visit(PetAgent a, double sit = 30) =>
        a.RequestVisit(TopSpot, TimeSpan.FromSeconds(sit), 0, "fidget_look");

    [Theory]
    [InlineData(HouseGuest.Owl)]
    [InlineData(HouseGuest.Dragon)]
    [InlineData(HouseGuest.Duck)]
    [InlineData(HouseGuest.Goose)]
    public void A_flyer_flies_to_a_top_a_hop_cannot_reach_and_peeks_from_the_top(HouseGuest species)
    {
        var (a, s) = Pet(species);
        a.CanReachProp(TopSpot).ShouldBeFalse();
        Visit(a).ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.FlyUp);
        a.View.Anim.ShouldBe("fly");
        a.Visiting.ShouldBeTrue();
        a.PerchClaim.ShouldNotBeNull();

        Until(a, () => a.AtVisit, 20).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
        s.FeetY.ShouldBe(500, 0.5);
        a.Perched.ShouldBeTrue();
        a.PerchCount.ShouldBe(1);
        a.PerchClaim.ShouldNotBeNull();
    }

    [Fact]
    public void After_the_sit_the_flyer_glides_down_and_lands_on_the_floor()
    {
        var (a, s) = Pet();
        a.ExpressiveEnabled = true;
        Visit(a, 20).ShouldBeTrue();
        Until(a, () => a.AtVisit, 20).ShouldBeTrue();
        Until(a, () => a.Phase == AgentPhase.GlideDown, 40).ShouldBeTrue();
        a.View.Anim.ShouldBe("glide");
        Until(a, () => a.Phase == AgentPhase.Stunned, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
        a.Perched.ShouldBeFalse();
        a.Visiting.ShouldBeFalse();
    }

    [Fact]
    public void Cancelling_the_visit_sends_the_perched_flyer_down_at_once()
    {
        var (a, _) = Pet();
        Visit(a, 60).ShouldBeTrue();
        Until(a, () => a.AtVisit, 20).ShouldBeTrue();
        a.CancelVisit();
        Until(a, () => a.Phase == AgentPhase.GlideDown, 3).ShouldBeTrue();
    }

    [Theory]
    [InlineData(HouseGuest.Dog)]
    [InlineData(HouseGuest.Fox)]
    [InlineData(HouseGuest.Other)]
    public void A_non_flyer_is_refused_a_top_it_cannot_hop_to(HouseGuest species)
    {
        var (a, _) = Pet(species);
        Visit(a).ShouldBeFalse();
        a.Visiting.ShouldBeFalse();
        a.Phase.ShouldNotBe(AgentPhase.FlyUp);
    }

    [Fact]
    public void With_the_switch_off_the_top_is_refused_so_the_peek_falls_back_to_below()
    {
        var (a, _) = Pet();
        a.ReachWindows = false;
        Visit(a).ShouldBeFalse();
        a.Visiting.ShouldBeFalse();
        // The caller's next candidate (a spot on the floor under the window) is accepted as today.
        a.RequestVisit(new PropTarget(800, 1032, null), TimeSpan.FromSeconds(30), 1, "fidget_look").ShouldBeTrue();
    }

    [Fact]
    public void The_planner_still_offers_the_top_edge_first_and_the_floor_as_the_fallback()
    {
        var spots = PeekPlanner.Candidates(new PxRect(500, 500, 1100, 900), 11, MovementMode.Platform, [Top], [Area], 128, 70);
        spots[0].Kind.ShouldBe(PeekKind.TopEdge);
        spots[^1].Kind.ShouldBe(PeekKind.Below);
    }

    [Fact]
    public void A_top_claimed_by_another_pet_is_skipped()
    {
        var (a, _) = Pet();
        var claims = new List<WindowRestSpot>();
        for (var x = 500; x <= 1100; x += 50) claims.Add(new WindowRestSpot(11, x, 500));
        a.WindowRestTakenByOthers = () => claims;
        Visit(a).ShouldBeFalse();
        a.WindowRestTakenByOthers = null;
        Visit(a).ShouldBeFalse(); // an unwired agent never flies either
    }

    [Theory]
    [InlineData("maximized")]
    [InlineData("too narrow")]
    [InlineData("too low")]
    [InlineData("too far")]
    public void A_top_that_fails_the_window_rest_rules_is_refused(string why)
    {
        var seg = why switch
        {
            "maximized" => new SurfaceSegment(11, 0, 1920, 0),
            "too narrow" => new SurfaceSegment(11, 600, 700, 500),
            "too low" => new SurfaceSegment(11, 500, 1100, 1000),
            _ => new SurfaceSegment(11, 1700, 1900, 500),
        };
        var (a, _) = Pet(world: World(seg));
        a.RequestVisit(new PropTarget(seg.X0 + 100, seg.Y, 11), TimeSpan.FromSeconds(30), 0, "fidget_look").ShouldBeFalse();
    }

    [Fact]
    public void A_window_that_moves_mid_flight_retargets_the_flight()
    {
        var (a, s) = Pet();
        Visit(a).ShouldBeTrue();
        Until(a, () => false, 0.3);
        s.State.ShouldBe(MotionState.Flying);
        s.SetWorld(World(new SurfaceSegment(11, 900, 1500, 450)));
        a.RevalidateFlight();
        s.FlightGoal!.Value.FeetY.ShouldBe(450);
        Until(a, () => a.AtVisit, 20).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
        s.FeetY.ShouldBe(450, 0.5);
    }

    [Fact]
    public void A_window_that_vanishes_mid_flight_ends_the_peek_with_a_glide()
    {
        var (a, s) = Pet();
        Visit(a).ShouldBeTrue();
        Until(a, () => false, 0.3);
        s.SetWorld(World());
        a.RevalidateFlight();
        a.Visiting.ShouldBeFalse();
        Until(a, () => a.Phase == AgentPhase.Stunned || a.Phase == AgentPhase.Resting, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032, 0.5);
        a.AtVisit.ShouldBeFalse();
    }

    [Fact]
    public void Switching_the_setting_off_in_flight_turns_the_peek_into_a_glide()
    {
        var (a, s) = Pet();
        Visit(a).ShouldBeTrue();
        Until(a, () => false, 0.3);
        a.ReachWindows = false;
        a.Tick(Dt);
        a.Visiting.ShouldBeFalse();
        Until(a, () => s.State == MotionState.Grounded, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032, 0.5);
    }

    [Fact]
    public void The_peeks_own_limits_still_hold_one_pet_and_a_busy_flyer_is_refused()
    {
        var (a, _) = Pet();
        Visit(a).ShouldBeTrue();
        Visit(a).ShouldBeFalse(); // already flying: not resting calmly (the controller also allows one visiting pet at a time)
        a.Visiting.ShouldBeTrue();
    }

    [Fact]
    public void A_non_flyers_seeded_run_is_unchanged_by_the_switch_and_the_wiring_and_never_flies()
    {
        List<(AgentPhase, double, double)> Run(bool wired, bool reach)
        {
            var (a, s) = PetAgentTests.Make(World(Top), 5);
            a.SetSpecies(SpeciesTraits.For(HouseGuest.Dog, 12));
            if (wired) a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
            a.ReachWindows = reach;
            var seen = new List<(AgentPhase, double, double)>();
            for (var i = 0; i < 30000; i++)
            {
                if (i % 3000 == 1) a.RequestVisit(TopSpot, TimeSpan.FromSeconds(30), 0, "fidget_look");
                a.Tick(Dt);
                seen.Add((a.Phase, s.Cx, s.FeetY));
            }
            return seen;
        }

        var baseline = Run(true, true);
        baseline.ShouldBe(Run(false, true));
        baseline.ShouldBe(Run(true, false));
        baseline.ShouldNotContain(x => x.Item1 == AgentPhase.FlyUp || x.Item1 == AgentPhase.GlideDown);
    }
}
