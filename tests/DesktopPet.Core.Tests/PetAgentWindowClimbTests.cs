using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0029: a climber walks to the side of an open window, climbs the outside of it and steps onto the top.</summary>
public class PetAgentWindowClimbTests
{
    private const double Dt = 0.016;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);
    private static readonly PxRect Frame = new(700, 500, 1300, 1000); // bottom 32 px above the floor: within hop reach
    private static readonly SurfaceSegment Top = new(11, 700, 1300, 500);

    private static WindowFacts Win(long id, PxRect frame) =>
        new(id, frame, frame, true, false, false, false, false, WindowShellKind.None);

    private static IReadOnlyList<WindowEdge> Edges(params WindowFacts[] topDown) => WindowEdges.Compute(topDown);

    private static BehaviorPlan Idle(double s = 5) => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(s));
    private static BehaviorPlan Walk(int dir) => new(Behavior.Walk, dir, 30, TimeSpan.FromSeconds(1));

    private static (PetAgent A, PetSimulation S) Climber(IReadOnlyList<WindowEdge>? edges = null, SurfaceSegment[]? tops = null,
        HouseGuest species = HouseGuest.Cat, int seed = 3, double cx = 300, double feet = 1032, PxRect? area = null, double scale = 1)
    {
        var world = TestLayouts.Wg(area ?? Area).WithSurfaces(tops ?? new[] { Top });
        var (a, s) = PetAgentTests.Make(world, seed, cx, feet, scale);
        a.SetSpecies(SpeciesTraits.For(species, 12));
        a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
        a.PlanOverride = _ => Idle();
        a.Reset();
        a.SetWindowEdges(edges ?? Edges(Win(11, Frame)));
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

    private static bool Climbs(PetAgent a, double seconds = 400)
    {
        a.PlanOverride = Pacing();
        var started = Until(a, () => a.Phase == AgentPhase.WindowClimb, seconds);
        a.PlanOverride = _ => Idle();
        return started;
    }

    [Fact]
    public void Exactly_the_five_climbers_have_the_trait()
    {
        Enum.GetValues<HouseGuest>().Where(g => SpeciesTraits.For(g, 12).WindowClimb > 0)
            .ShouldBe([HouseGuest.Cat, HouseGuest.Gecko, HouseGuest.Monkey, HouseGuest.RedPanda, HouseGuest.Snake], ignoreOrder: true);
        SpeciesTraits.Neutral.WindowClimb.ShouldBe(0);
        SpeciesTraits.For(HouseGuest.Other, 12).WindowClimb.ShouldBe(0);
        SpeciesTraits.For(HouseGuest.Owl, 12).WindowClimb.ShouldBe(0);
        SpeciesTraits.For(HouseGuest.Dragon, 12).WindowClimb.ShouldBe(0);
        SpeciesTraits.For(HouseGuest.Frog, 12).WindowClimb.ShouldBe(0); // Climb is 0.5 there: the old trait cannot pick the five
    }

    [Theory]
    [InlineData(HouseGuest.Cat)]
    [InlineData(HouseGuest.Gecko)]
    [InlineData(HouseGuest.Monkey)]
    [InlineData(HouseGuest.RedPanda)]
    [InlineData(HouseGuest.Snake)]
    public void A_climber_walks_to_the_side_climbs_it_and_steps_onto_the_top(HouseGuest species)
    {
        var (a, s) = Climber(species: species);
        a.CanWindowClimb.ShouldBeTrue();
        Climbs(a).ShouldBeTrue();
        a.Now.TotalSeconds.ShouldBeGreaterThanOrEqualTo(PetAgent.FirstWindowClimbDelaySeconds);
        a.View.Moving.ShouldBeTrue();
        a.SaveRequested.ShouldBeFalse();
        a.UntilBehaviourEnd.ShouldBeNull();
        a.PerchClaim!.Value.WindowId.ShouldBe(11);
        var anims = new List<string> { a.View.Anim };
        var fromLeft = s.Cx < 700;
        Until(a, () =>
        {
            if (a.Phase != AgentPhase.WindowClimb) return true;
            if (anims[^1] != a.View.Anim) anims.Add(a.View.Anim);
            return false;
        }, 80).ShouldBeTrue();
        anims.ShouldBe(new[] { "walk", "climb", "climb_top" });
        a.Phase.ShouldBe(AgentPhase.Resting);
        s.SupportSurfaceId.ShouldBe(11);
        s.FeetY.ShouldBe(500);
        a.WindowClimbCount.ShouldBe(1);
        a.Perched.ShouldBeTrue(); // ADR 0029: it keeps a perch, so it keeps its claim and can be called down
        a.PerchClaim.ShouldNotBeNull();
        a.SaveRequested.ShouldBeTrue();
        fromLeft.ShouldBeTrue();
        s.Cx.ShouldBeInRange(700, 760); // the left corner
    }

    [Fact]
    public void The_pet_hugs_the_outside_of_the_side_while_it_climbs_and_faces_the_wall()
    {
        var (a, s) = Climber();
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.View.Anim == "climb", 30).ShouldBeTrue();
        s.Cx.ShouldBe(700 - s.BodyWidthPx / 2.0, 1);
        a.View.FacingLeft.ShouldBeFalse();
        var feet = s.FeetY;
        a.Tick(0.5);
        s.FeetY.ShouldBeLessThan(feet);
    }

    [Fact]
    public void A_right_side_climb_faces_left_and_stands_on_the_right_corner()
    {
        var (a, s) = Climber(cx: 1600);
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.View.Anim == "climb", 30).ShouldBeTrue();
        s.Cx.ShouldBe(1300 + s.BodyWidthPx / 2.0, 1);
        a.View.FacingLeft.ShouldBeTrue();
        Until(a, () => a.Phase != AgentPhase.WindowClimb, 80).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
        s.Cx.ShouldBeInRange(1240, 1300);
    }

    [Theory]
    [InlineData(HouseGuest.Dog)]
    [InlineData(HouseGuest.Fox)]
    [InlineData(HouseGuest.Owl)]
    [InlineData(HouseGuest.Frog)]
    [InlineData(HouseGuest.Other)]
    public void A_non_climber_never_climbs_and_its_seeded_run_does_not_change(HouseGuest species)
    {
        List<(AgentPhase, double, double)> Run(bool edges)
        {
            var (a, s) = PetAgentTests.Make(TestLayouts.Wg(Area).WithSurfaces(new[] { Top }), 5);
            a.SetSpecies(SpeciesTraits.For(species, 12));
            a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
            if (edges) a.SetWindowEdges(Edges(Win(11, Frame)));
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
        with.ShouldNotContain(x => x.Item1 == AgentPhase.WindowClimb);
    }

    [Fact]
    public void A_climber_with_the_switch_off_follows_the_same_seeded_run_as_one_with_no_windows()
    {
        List<(AgentPhase, double, double)> Run(bool windows)
        {
            var (a, s) = PetAgentTests.Make(TestLayouts.Wg(Area).WithSurfaces(new[] { Top }), 5);
            a.SetSpecies(SpeciesTraits.For(HouseGuest.Cat, 12));
            a.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
            a.ReachWindows = false;
            if (windows) a.SetWindowEdges(Edges(Win(11, Frame)));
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

    [Theory]
    [InlineData("switch off")]
    [InlineData("not allowed")]
    [InlineData("not wired")]
    [InlineData("frozen")]
    [InlineData("house request")]
    [InlineData("food")]
    [InlineData("bowl")]
    [InlineData("whole desktop")]
    [InlineData("on a window")]
    [InlineData("no windows")]
    [InlineData("no bias")]
    public void No_climb_when(string why)
    {
        var low = new SurfaceSegment(12, 150, 400, 900);
        var (a, s) = why == "on a window" ? Climber(tops: new[] { Top, low }, cx: 300, feet: 900) : Climber();
        var pacing = Pacing();
        a.PlanOverride = pacing;
        switch (why)
        {
            case "switch off": a.ReachWindows = false; break;
            case "not allowed": a.FlightsAllowed = false; break; // toys and pranks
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
                a.SetFood(new PropTarget(100, 500, 99));
                break;
            case "bowl": a.SetBowlSpot(new PropTarget(100, 500, 99)); break;
            case "whole desktop": a.SetMovementMode(MovementMode.FreeRoam); break;
            case "on a window": s.SupportSurfaceId.ShouldBe(12); break;
            case "no windows": a.SetWindowEdges(Array.Empty<WindowEdge>()); break;
            case "no bias": a.SetBias(NeedsBias.Neutral with { JumpMultiplier = 0 }); break; // Calm lowers the rate through the same multiplier
        }
        Until(a, () => a.Phase == AgentPhase.WindowClimb, 400).ShouldBeFalse();
        a.WindowClimbCount.ShouldBe(0);
    }

    [Fact]
    public void The_first_climb_waits_a_minute_and_later_ones_wait_the_gap()
    {
        var (a, s) = Climber();
        a.PlanOverride = Pacing();
        Until(a, () => a.Phase == AgentPhase.WindowClimb, PetAgent.FirstWindowClimbDelaySeconds - 1).ShouldBeFalse();
        Until(a, () => a.Phase == AgentPhase.WindowClimb, 400).ShouldBeTrue();
        var began = a.Now.TotalSeconds;
        a.PlanOverride = _ => Idle();
        Until(a, () => a.Phase != AgentPhase.WindowClimb, 80).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
        // Put it back on the floor and offer walks: nothing before the gap is over.
        s.Place(300, 1032);
        a.Cancel();
        a.PlanOverride = Pacing();
        Until(a, () => a.Phase == AgentPhase.WindowClimb, began + PetAgent.WindowClimbGapSeconds - a.Now.TotalSeconds - 1).ShouldBeFalse();
        Until(a, () => a.Phase == AgentPhase.WindowClimb, 400).ShouldBeTrue();
    }

    [Theory]
    [InlineData("bottom out of reach")]
    [InlineData("sides covered")]
    [InlineData("corner covered")]
    [InlineData("top too narrow")]
    [InlineData("maximized")]
    [InlineData("claimed by another pet")]
    [InlineData("no top piece")]
    [InlineData("rise too small")]
    public void No_climb_when_the_window_does_not_qualify(string why)
    {
        var edges = Edges(Win(11, Frame));
        var tops = new[] { Top };
        Func<IEnumerable<WindowRestSpot>>? claims = null;
        switch (why)
        {
            case "bottom out of reach": edges = Edges(Win(11, new PxRect(700, 500, 1300, 800))); break; // 232 px above the floor
            case "sides covered": edges = Edges(Win(12, new PxRect(500, 600, 1500, 900)), Win(11, Frame)); break;
            case "corner covered": tops = new[] { new SurfaceSegment(11, 900, 1100, 500) }; break;
            case "top too narrow": tops = new[] { new SurfaceSegment(11, 700, 780, 500) }; break;
            case "maximized": // same window as the control test below, only its top is the screen edge
                edges = Edges(Win(11, new PxRect(100, 0, 1800, 1032)));
                tops = new[] { new SurfaceSegment(11, 100, 1800, 0) };
                break;
            case "claimed by another pet": claims = () => new[] { new WindowRestSpot(11, 760, 500) }; break;
            case "no top piece": tops = Array.Empty<SurfaceSegment>(); break;
            case "rise too small": edges = Edges(Win(11, new PxRect(700, 1000, 1300, 1040))); tops = new[] { new SurfaceSegment(11, 700, 1300, 1000) }; break;
        }
        var (a, _) = Climber(edges, tops);
        if (claims is not null) a.WindowRestTakenByOthers = claims;
        Climbs(a, 600).ShouldBeFalse();
    }

    [Fact]
    public void The_maximized_case_is_only_blocked_by_the_top_being_the_screen_edge()
    {
        // Control: the same wide window one pet-height lower is climbed, so the maximized case above fails for the top alone.
        var (a, _) = Climber(Edges(Win(11, new PxRect(100, 70, 1800, 1032))), new[] { new SurfaceSegment(11, 100, 1800, 70) });
        Climbs(a).ShouldBeTrue();
    }

    [Fact]
    public void A_settled_pet_never_climbs_but_the_same_pet_unsettled_does()
    {
        var (control, _) = Climber();
        Climbs(control).ShouldBeTrue();
        var (a, _) = Climber();
        a.SetSettled(true);
        Climbs(a, 600).ShouldBeFalse();
    }

    [Fact]
    public void A_covered_side_is_skipped_but_the_free_side_is_used()
    {
        // Another window above covers the left side strip only.
        var edges = Edges(Win(12, new PxRect(600, 600, 710, 900)), Win(11, Frame));
        var (a, s) = Climber(edges, cx: 1600);
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.View.Anim == "climb", 40).ShouldBeTrue();
        s.Cx.ShouldBeGreaterThan(1300); // the right side
    }

    [Fact]
    public void Switching_off_mid_climb_lets_go_and_falls()
    {
        var (a, s) = Climber();
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.View.Anim == "climb", 40).ShouldBeTrue();
        Until(a, () => s.FeetY < 900, 20).ShouldBeTrue();
        a.ReachWindows = false;
        a.Tick(Dt);
        a.Phase.ShouldBe(AgentPhase.Falling);
        s.State.ShouldBe(MotionState.Airborne);
        Until(a, () => s.State == MotionState.Grounded, 5).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBeNull();
    }

    [Fact]
    public void A_window_that_moves_mid_climb_makes_the_pet_let_go()
    {
        var (a, s) = Climber();
        Climbs(a).ShouldBeTrue();
        Until(a, () => s.FeetY < 900, 40).ShouldBeTrue();
        var moved = new PxRect(900, 500, 1500, 1000);
        s.SetWorld(TestLayouts.Wg(Area).WithSurfaces(new[] { new SurfaceSegment(11, 900, 1500, 500) }));
        a.SetWindowEdges(Edges(Win(11, moved)));
        a.RevalidateWindowClimb();
        a.Phase.ShouldBe(AgentPhase.Falling);
        Until(a, () => s.State == MotionState.Grounded, 5).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBeNull();
    }

    [Fact]
    public void A_window_that_closes_or_gets_covered_mid_climb_makes_the_pet_let_go()
    {
        foreach (var covered in new[] { false, true })
        {
            var (a, s) = Climber();
            Climbs(a).ShouldBeTrue();
            Until(a, () => s.FeetY < 900, 40).ShouldBeTrue();
            if (covered) a.SetWindowEdges(Edges(Win(12, new PxRect(600, 520, 800, 900)), Win(11, Frame)));
            else
            {
                s.SetWorld(TestLayouts.Wg(Area));
                a.SetWindowEdges(Array.Empty<WindowEdge>());
            }
            a.RevalidateWindowClimb();
            a.Phase.ShouldBe(AgentPhase.Falling);
        }
    }

    [Fact]
    public void A_corner_covered_on_arrival_drops_the_pet()
    {
        var (a, s) = Climber();
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.View.Anim == "climb", 40).ShouldBeTrue();
        s.SetWorld(TestLayouts.Wg(Area).WithSurfaces(new[] { new SurfaceSegment(11, 900, 1100, 500) }));
        Until(a, () => a.Phase != AgentPhase.WindowClimb, 40).ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.Falling);
        s.SupportSurfaceId.ShouldBeNull();
        Until(a, () => s.State == MotionState.Grounded, 5).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void A_click_waits_and_reactions_are_refused_while_climbing()
    {
        var (a, s) = Climber();
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.View.Anim == "climb", 40).ShouldBeTrue();
        a.Cancel();
        a.Phase.ShouldBe(AgentPhase.WindowClimb);
        a.Stun(TimeSpan.FromSeconds(1), "idle").ShouldBeFalse();
        a.Phase.ShouldBe(AgentPhase.WindowClimb);
    }

    [Fact]
    public void Holding_a_climbing_pet_ends_the_climb_cleanly()
    {
        var (a, s) = Climber();
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.View.Anim == "climb", 40).ShouldBeTrue();
        a.Hold();
        a.Phase.ShouldBe(AgentPhase.Held);
        a.PerchClaim.ShouldBeNull();
        a.Release(0, 0, false);
        Until(a, () => s.State == MotionState.Grounded, 6).ShouldBeTrue();
        a.Phase.ShouldNotBe(AgentPhase.WindowClimb);
    }

    [Fact]
    public void The_loop_runs_at_the_motion_rate_while_climbing_and_rests_on_the_top()
    {
        TimeSpan? Decide(PetAgent p) => LoopPlanner.Decide(new LoopInputs(p.View.Moving,
            TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(5), null, null, false, false));
        var (a, s) = Climber();
        Climbs(a).ShouldBeTrue();
        Decide(a).ShouldBe(TimeSpan.FromMilliseconds(16)); // walking to the foot
        Until(a, () => a.View.Anim == "climb", 40).ShouldBeTrue();
        Decide(a).ShouldBe(TimeSpan.FromMilliseconds(16));
        Until(a, () => a.View.Anim == "climb_top", 40).ShouldBeTrue();
        Decide(a).ShouldBe(TimeSpan.FromMilliseconds(16));
        Until(a, () => a.Phase != AgentPhase.WindowClimb, 40).ShouldBeTrue();
        Decide(a).ShouldBe(TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public void A_pet_on_a_window_top_is_still_offered_no_wall()
    {
        var (a, s) = Climber(Edges(Win(11, new PxRect(100, 500, 700, 1000))), new[] { new SurfaceSegment(11, 100, 700, 500) }, cx: 50);
        a.BuildContext().ClimbWallDirection.ShouldBe(-1); // on the floor the left screen edge is a wall
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.Phase != AgentPhase.WindowClimb, 80).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11);
        a.BuildContext().ClimbWallDirection.ShouldBe(0); // D-08 stays: never a wall from a window top
    }

    [Fact]
    public void Window_sides_report_the_covered_part_and_skip_windows_that_cannot_be_floors()
    {
        var covering = Win(12, new PxRect(0, 700, 710, 800));
        var edges = Edges(covering, Win(11, Frame), WindowFacts_Tool(13));
        edges.Count.ShouldBe(2);
        var e = edges.Single(x => x.Id == 11);
        (e.Left, e.Right, e.Top, e.Bottom).ShouldBe((700, 1300, 500, 1000));
        e.LeftClearBottom.ShouldBe(700); // covered from y = 700 down
        e.RightClearBottom.ShouldBe(1000);
        e.X(WallSide.Left).ShouldBe(700);
        e.ClearBottom(WallSide.Right).ShouldBe(1000);
    }

    private static void Climbed(PetAgent a)
    {
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.Phase != AgentPhase.WindowClimb, 200).ShouldBeTrue();
    }

    [Fact]
    public void The_claim_is_kept_after_arrival_so_nobody_else_picks_the_same_spot()
    {
        var (a, _) = Climber();
        Climbed(a);
        a.Perched.ShouldBeTrue();
        var claim = a.PerchClaim!.Value;
        claim.WindowId.ShouldBe(11);
        var (b, _) = Climber(species: HouseGuest.Monkey, seed: 4);
        b.WindowRestTakenByOthers = () => new[] { claim };
        Climbs(b, 600).ShouldBeFalse(); // the corner is taken
        var (c, _) = Climber(species: HouseGuest.Monkey, seed: 4);
        Climbs(c, 600).ShouldBeTrue(); // control: free corner
    }

    [Fact]
    public void A_tall_climb_is_not_cut_short()
    {
        var tall = new PxRect(0, 0, 1920, 3000);
        var (a, s) = Climber(Edges(Win(11, new PxRect(700, 600, 1300, 2968))), new[] { new SurfaceSegment(11, 700, 1300, 600) },
            feet: 3000, area: tall);
        Climbs(a).ShouldBeTrue();
        Until(a, () => a.Phase != AgentPhase.WindowClimb, 300).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(11); // 2400 px at 60 art px/s is 40 s of climbing alone
        s.FeetY.ShouldBe(600);
    }

    [Fact]
    public void A_small_pet_climbs_and_stands_on_the_top_too()
    {
        var (a, s) = Climber(Edges(Win(11, new PxRect(700, 500, 1300, 1010))), species: HouseGuest.Gecko, scale: 0.5, cx: 550); // the walk limit scales with the pet
        Climbed(a);
        s.SupportSurfaceId.ShouldBe(11);
        s.FeetY.ShouldBe(500);
        a.WindowClimbCount.ShouldBe(1);
    }

    [Fact]
    public void A_climbed_pet_glides_down_at_the_end_of_its_perch_and_lands_on_the_floor()
    {
        var (a, s) = Climber();
        Climbed(a);
        Until(a, () => a.Phase == AgentPhase.GlideDown, PetAgent.PerchMaxSeconds + 10).ShouldBeTrue();
        Until(a, () => s.State == MotionState.Grounded, 30).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
        a.Perched.ShouldBeFalse();
        a.PerchClaim.ShouldBeNull();
    }

    [Fact]
    public void A_food_request_brings_a_climbed_pet_down()
    {
        var (a, s) = Climber();
        Climbed(a);
        a.AnswersFood = true;
        a.SetFood(new PropTarget(100, 500, 99));
        Until(a, () => a.Phase == AgentPhase.GlideDown, 5).ShouldBeTrue();
        Until(a, () => s.State == MotionState.Grounded, 30).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBeNull();
    }

    [Fact]
    public void A_house_request_brings_a_climbed_pet_down()
    {
        var (a, s) = Climber();
        Climbed(a);
        a.RequestHome(TimeSpan.FromSeconds(30), run: false);
        Until(a, () => a.Phase == AgentPhase.GlideDown, 5).ShouldBeTrue();
    }

    [Fact]
    public void Switching_the_setting_off_brings_a_climbed_pet_down_at_its_next_choice()
    {
        var (a, s) = Climber();
        Climbed(a);
        a.ReachWindows = false;
        Until(a, () => a.Phase == AgentPhase.GlideDown, 12).ShouldBeTrue();
        Until(a, () => s.State == MotionState.Grounded, 30).ShouldBeTrue();
        s.SupportSurfaceId.ShouldBeNull();
    }

    private static WindowFacts WindowFacts_Tool(long id) =>
        new(id, Frame, Frame, true, false, false, true, false, WindowShellKind.None);
}
