using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0023: the winged pets fly up to a window top, rest there and glide back down; every unthrown fall is a glide.</summary>
public class PetAgentFlightTests
{
    private const double Dt = 0.016;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);
    private static readonly SurfaceSegment Top = new(11, 500, 1100, 500);

    private static WorldGeometry World(params SurfaceSegment[] tops) => TestLayouts.Wg(Area).WithSurfaces(tops);

    private static BehaviorPlan Idle(double s = 5) => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(s));
    private static BehaviorPlan Walk(int dir) => new(Behavior.Walk, dir, 30, TimeSpan.FromSeconds(1));

    private static (PetAgent A, PetSimulation S) Flyer(WorldGeometry? world = null, double cx = 800, double feet = 1032,
        HouseGuest species = HouseGuest.Owl, int seed = 3)
    {
        var (a, s) = PetAgentTests.Make(world ?? World(Top), seed, cx, feet);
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

    /// <summary>Waits out the first delay, then offers walks until one rolls a flight.</summary>
    private static void TakeOff(PetAgent a, double seconds = 400)
    {
        a.PlanOverride = Pacing();
        Until(a, () => a.Phase == AgentPhase.FlyUp, seconds).ShouldBeTrue();
        a.PlanOverride = _ => Idle();
    }

    private static void Perch(PetAgent a, PetSimulation s)
    {
        TakeOff(a);
        Until(a, () => a.Perched, 20).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
    }

    [Theory]
    [InlineData(HouseGuest.Owl)]
    [InlineData(HouseGuest.Dragon)]
    [InlineData(HouseGuest.Duck)]
    [InlineData(HouseGuest.Goose)]
    public void Winged_pets_can_fly_and_others_cannot(HouseGuest species)
    {
        Flyer(species: species).A.CanFly.ShouldBeTrue();
        Flyer(species: HouseGuest.Dog).A.CanFly.ShouldBeFalse();
        Flyer(species: HouseGuest.Other).A.CanFly.ShouldBeFalse();
    }

    [Theory]
    [InlineData(HouseGuest.Dog)]
    [InlineData(HouseGuest.Fox)]
    [InlineData(HouseGuest.Other)]
    public void A_non_flyer_never_flies_and_draws_the_same_random_numbers_as_before(HouseGuest species)
    {
        List<(AgentPhase, double, double)> Run(bool wired)
        {
            var (a, s) = PetAgentTests.Make(World(Top), 5);
            a.SetSpecies(SpeciesTraits.For(species, 12));
            if (wired) a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
            var seen = new List<(AgentPhase, double, double)>();
            for (var i = 0; i < 40000; i++)
            {
                a.Tick(Dt);
                seen.Add((a.Phase, s.Cx, s.FeetY));
            }
            return seen;
        }

        var with = Run(true);
        with.ShouldBe(Run(false));
        with.ShouldNotContain(x => x.Item1 == AgentPhase.FlyUp || x.Item1 == AgentPhase.GlideDown);
    }

    [Fact]
    public void Flies_up_perches_glides_down_lands_and_waits_before_the_next_flight()
    {
        var (a, s) = Flyer();
        a.ExpressiveEnabled = true;
        TakeOff(a);
        a.Now.TotalSeconds.ShouldBeGreaterThanOrEqualTo(PetAgent.FirstFlightDelaySeconds);
        a.View.Anim.ShouldBe("fly");
        a.View.Moving.ShouldBeTrue();
        a.SaveRequested.ShouldBeFalse();
        a.UntilBehaviourEnd.ShouldBeNull();
        var claim = a.PerchClaim!.Value;
        claim.WindowId.ShouldBe(11);
        var took = a.Now.TotalSeconds;

        Until(a, () => a.Perched, 20).ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.Resting);
        a.PerchCount.ShouldBe(1);
        s.SupportSurfaceId.ShouldBe(11);
        a.PerchClaim.ShouldBe(claim);
        a.View.Moving.ShouldBeFalse();
        a.SaveRequested.ShouldBeTrue();

        Until(a, () => a.Phase == AgentPhase.GlideDown, PetAgent.PerchMaxSeconds + 10).ShouldBeTrue();
        a.View.Anim.ShouldBe("glide");
        a.View.Moving.ShouldBeTrue();
        a.SaveRequested.ShouldBeFalse();
        Until(a, () => a.Phase == AgentPhase.Stunned, 20).ShouldBeTrue();
        a.View.Anim.ShouldBe("land");
        s.FeetY.ShouldBe(1032);
        a.Perched.ShouldBeFalse();
        a.PerchClaim.ShouldBeNull();

        a.PlanOverride = Pacing();
        Until(a, () => a.Phase == AgentPhase.FlyUp, took + PetAgent.FlightGapSeconds - a.Now.TotalSeconds - 1).ShouldBeFalse();
        Until(a, () => a.Phase == AgentPhase.FlyUp, 400).ShouldBeTrue();
    }

    [Theory]
    [InlineData("not allowed")]
    [InlineData("settled")]
    [InlineData("not wired")]
    [InlineData("frozen")]
    [InlineData("house request")]
    [InlineData("food")]
    [InlineData("bowl")]
    [InlineData("on a window")]
    [InlineData("whole desktop")]
    public void No_flight_when(string why)
    {
        var low = new SurfaceSegment(12, 600, 1000, 900);
        var (a, s) = why == "on a window" ? Flyer(World(Top, low), 800, 900) : Flyer();
        var pacing = Pacing();
        a.PlanOverride = pacing;
        switch (why)
        {
            case "not allowed": a.FlightsAllowed = false; break;
            case "settled":
                a.SetSettled(true);
                a.PlanOverride = _ => Idle(1);
                break;
            case "not wired": a.WindowRestTakenByOthers = null; break;
            case "frozen": a.SetFrozen(true); break;
            case "house request":
                a.PlanOverride = c =>
                {
                    a.RequestHome(TimeSpan.FromSeconds(30), run: false);
                    return pacing(c);
                };
                break;
            case "food":
                a.AnswersFood = true;
                a.SetFood(new PropTarget(100, 500, 99)); // out of reach: offered, never walked to
                break;
            case "bowl": a.SetBowlSpot(new PropTarget(100, 500, 99)); break;
            case "on a window":
                // Short steps keep the pet on its window top.
                s.SupportSurfaceId.ShouldBe(12);
                break;
            case "whole desktop": a.SetMovementMode(MovementMode.FreeRoam); break;
        }
        Until(a, () => a.Phase == AgentPhase.FlyUp, 300).ShouldBeFalse();
        a.PerchCount.ShouldBe(0);
    }

    [Fact]
    public void A_rest_only_pet_never_flies()
    {
        var sim = PhysicsStepTests.Sim(World(Top));
        sim.Place(800, 1032);
        var a = new PetAgent(sim, new BehaviorSelector(new Random(1)), new Random(2), restOnly: true);
        a.SetSpecies(SpeciesTraits.For(HouseGuest.Owl, 12));
        a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
        Until(a, () => a.Phase == AgentPhase.FlyUp, 600).ShouldBeFalse();
    }

    [Fact]
    public void The_loop_runs_at_the_motion_rate_in_flight_and_rests_on_the_perch()
    {
        TimeSpan? Decide(PetAgent p) => LoopPlanner.Decide(new LoopInputs(p.View.Moving,
            TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(5), null, null, false, false));
        var (a, s) = Flyer();
        TakeOff(a);
        Decide(a).ShouldBe(TimeSpan.FromMilliseconds(16));
        Until(a, () => a.Perched, 20).ShouldBeTrue();
        Decide(a).ShouldBe(TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public void A_whole_desktop_flyer_flies_up_to_a_window_rest()
    {
        var (a, s) = Flyer();
        a.PlanOverride = Pacing();
        a.SetMovementMode(MovementMode.FreeRoam);
        Until(a, () => a.Phase == AgentPhase.Walking && s.FreeGoal?.FeetY == 500, 600).ShouldBeTrue();
        a.View.Anim.ShouldBe("fly");
    }

    [Fact]
    public void A_moved_window_is_followed()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        s.SetWorld(World(new SurfaceSegment(11, 900, 1500, 450)));
        a.RevalidateFlight();
        a.Phase.ShouldBe(AgentPhase.FlyUp);
        s.FlightGoal!.Value.FeetY.ShouldBe(450);
        Until(a, () => a.Perched, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(450);
        s.Cx.ShouldBeGreaterThanOrEqualTo(900 + 24);
    }

    [Fact]
    public void A_window_gone_mid_flight_becomes_a_glide()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        Until(a, () => s.FeetY < 850, 10).ShouldBeTrue();
        s.SetWorld(World());
        a.RevalidateFlight();
        a.Phase.ShouldBe(AgentPhase.GlideDown);
        a.PerchClaim.ShouldBeNull();
        Until(a, () => s.State == MotionState.Grounded, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void Arriving_where_the_window_no_longer_is_becomes_a_glide()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        s.SetWorld(World()); // no refresh has reached the agent yet
        Until(a, () => a.Phase == AgentPhase.GlideDown, 20).ShouldBeTrue();
        a.Perched.ShouldBeFalse();
    }

    [Fact]
    public void A_window_gone_under_a_perched_pet_becomes_a_glide()
    {
        var (a, s) = Flyer();
        Perch(a, s);
        s.SetWorld(World());
        Until(a, () => a.Phase == AgentPhase.GlideDown, 2).ShouldBeTrue();
        a.LastEvents.ShouldBe(SimEvents.FellOff);
        Until(a, () => s.State == MotionState.Grounded, 20).ShouldBeTrue();
        a.Tick(Dt);
        a.Perched.ShouldBeFalse();
    }

    [Fact]
    public void A_flight_that_takes_too_long_glides_down()
    {
        var wide = new PxRect(0, 0, 9000, 1032);
        var (a, s) = Flyer(TestLayouts.Wg(wide).WithSurfaces(new[] { Top }));
        TakeOff(a);
        s.RetargetFlight(8800, 200);
        var started = a.Now.TotalSeconds;
        Until(a, () => a.Phase == AgentPhase.GlideDown, 20).ShouldBeTrue();
        (a.Now.TotalSeconds - started).ShouldBe(PetAgent.FlightMaxSeconds, 0.1);
    }

    [Fact]
    public void Grabbed_mid_flight_a_slow_release_glides_and_a_throw_falls()
    {
        var (a, s) = Flyer();
        a.ExpressiveEnabled = true;
        TakeOff(a);
        Until(a, () => s.FeetY < 800, 10).ShouldBeTrue();
        a.Hold();
        a.Phase.ShouldBe(AgentPhase.Held);
        s.FlightGoal.ShouldBeNull();
        a.Release(0, 0, false);
        a.Phase.ShouldBe(AgentPhase.GlideDown);
        a.Hold();
        a.Release(200, -100, true);
        a.Phase.ShouldBe(AgentPhase.Falling);
        a.View.Anim.ShouldBe("thrown");
        Until(a, () => a.Phase == AgentPhase.GlideDown, 0.3).ShouldBeFalse();
    }

    [Fact]
    public void A_click_does_not_stop_a_flight()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        a.Cancel();
        a.Stun(TimeSpan.FromSeconds(1), "happy").ShouldBeFalse();
        a.Dodge(1, TimeSpan.FromSeconds(1)).ShouldBeFalse();
        a.Annoy(TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(1)).ShouldBeFalse();
        a.BeginNap().ShouldBeFalse();
        a.Phase.ShouldBe(AgentPhase.FlyUp);
        s.State.ShouldBe(MotionState.Flying);
    }

    [Fact]
    public void Pranks_toys_play_and_visits_refuse_a_flying_pet()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        a.BeginCursorPrank(s.Cx + 20, s.FeetY - 40, 20).ShouldBeFalse();
        a.ToyReady.ShouldBeFalse();
        a.CalmForPlay.ShouldBeFalse();
        a.PlayMoveTo(100, 1032, false).ShouldBeFalse();
        a.RequestVisit(new PropTarget(100, 1032, null), TimeSpan.FromSeconds(10), 0, "idle").ShouldBeFalse();
    }

    [Fact]
    public void Hidden_and_back_mid_air_glides()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        Until(a, () => s.FeetY < 800, 10).ShouldBeTrue();
        a.SetFrozen(true);
        var (x, y) = (s.Cx, s.FeetY);
        for (var i = 0; i < 100; i++) a.Tick(Dt);
        (s.Cx, s.FeetY).ShouldBe((x, y));
        a.SetFrozen(false);
        a.Phase.ShouldBe(AgentPhase.GlideDown);
    }

    [Fact]
    public void A_jump_off_the_perch_becomes_a_glide()
    {
        var (a, s) = Flyer(World(new SurfaceSegment(11, 700, 830, 500)), 1100);
        Perch(a, s);
        var dir = s.Cx < 765 ? -1 : 1;
        a.PlanOverride = _ => new BehaviorPlan(Behavior.Jump, dir, 0, TimeSpan.Zero);
        Until(a, () => a.Phase == AgentPhase.GlideDown, PetAgent.PerchMaxSeconds + 30).ShouldBeTrue();
        a.PlanOverride = _ => Idle();
        Until(a, () => s.State == MotionState.Grounded, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void A_toy_pounce_off_the_perch_becomes_a_glide()
    {
        var (a, s) = Flyer(World(new SurfaceSegment(11, 700, 830, 500)), 1100);
        Perch(a, s);
        a.ToyPounce(s.Cx < 765 ? -1 : 1).ShouldBeTrue();
        Until(a, () => a.Phase == AgentPhase.GlideDown, 3).ShouldBeTrue();
        a.ToyPlay.ShouldBe(ToyPlayStage.None);
        Until(a, () => s.State == MotionState.Grounded, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(480)]
    public void A_slow_release_above_a_window_lands_on_it(double feet)
    {
        var (a, s) = Flyer(World(Top), 800, feet);
        a.Hold();
        a.Release(0, 0, false);
        Until(a, () => s.State == MotionState.Grounded, 20).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
        s.FeetY.ShouldBe(500);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_window_closed_under_a_released_pet_glides_on_to_the_floor(bool refreshed)
    {
        var (a, s) = Flyer(World(Top), 800, 200);
        a.Hold();
        a.Release(0, 0, false);
        a.Phase.ShouldBe(AgentPhase.GlideDown);
        s.FlightGoal!.Value.FeetY.ShouldBe(500);
        s.SetWorld(World());
        if (refreshed)
        {
            a.RevalidateFlight();
            s.FlightGoal!.Value.FeetY.ShouldBe(1032);
        }
        Until(a, () => s.State == MotionState.Grounded, 20).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void A_failed_glide_falls_and_does_not_start_another()
    {
        var (a, s) = Flyer(World(), 800, 200);
        a.Phase.ShouldBe(AgentPhase.GlideDown);
        s.RetargetFlight(-500, s.FeetY);
        Until(a, () => a.Phase == AgentPhase.Falling, 20).ShouldBeTrue();
        Until(a, () => a.Phase == AgentPhase.GlideDown, 3).ShouldBeFalse();
        s.State.ShouldBe(MotionState.Grounded);
    }

    [Fact]
    public void A_dropped_pet_glides_but_a_window_just_below_is_landed_on()
    {
        var (a, _) = Flyer(World(), 800, 300);
        a.Phase.ShouldBe(AgentPhase.GlideDown);
        a.View.Anim.ShouldBe("glide");

        var (b, t) = Flyer(World(Top), 800, 480);
        b.Phase.ShouldBe(AgentPhase.Falling);
        Until(b, () => t.State == MotionState.Grounded, 3).ShouldBeTrue();
        t.SupportSurfaceId.ShouldBe(11);

        var (c, _) = Flyer(World(), 800, 1010); // only a little way down
        c.Phase.ShouldBe(AgentPhase.Falling);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_food_offer_or_house_request_ends_the_perch_early(bool food)
    {
        var (a, s) = Flyer();
        Perch(a, s);
        a.AnswersFood = true;
        if (food) a.SetFood(new PropTarget(200, 1032, null));
        else
        {
            a.SetHome(new PropTarget(200, 1032, null));
            a.RequestHome(TimeSpan.FromSeconds(30), run: true);
        }
        Until(a, () => a.Phase == AgentPhase.GlideDown, 2).ShouldBeTrue();
        Until(a, () => a.Phase is AgentPhase.Running or AgentPhase.Walking, 20).ShouldBeTrue();
    }

    [Fact]
    public void Switching_to_the_whole_desktop_ends_the_flight_and_back_in_mid_air_glides()
    {
        var (a, s) = Flyer();
        TakeOff(a);
        Until(a, () => s.FeetY < 800, 10).ShouldBeTrue();
        a.SetMovementMode(MovementMode.FreeRoam);
        s.State.ShouldBe(MotionState.Grounded);
        a.Phase.ShouldNotBe(AgentPhase.FlyUp);
        a.PerchClaim.ShouldBeNull();
        s.SetWalkIntent(0);
        a.SetMovementMode(MovementMode.Platform);
        a.Phase.ShouldBe(AgentPhase.GlideDown);
    }
}
