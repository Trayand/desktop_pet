using DesktopPet.Core.Work;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>"React to how you work": the agent's peek visit, reading nap and yawn-stretch, in both movement modes.</summary>
public class WorkWatchAgentTests
{
    private const double Dt = 0.016;

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));

    private static (PetAgent Agent, PetSimulation Sim) Setup(WorldGeometry w, double cx, double feet)
    {
        var (a, s) = PetAgentTests.Make(w, 1, cx, feet);
        for (var i = 0; i < 4000 && s.State != MotionState.Grounded; i++) a.Tick(Dt);
        s.State.ShouldBe(MotionState.Grounded);
        a.PlanOverride = _ => LongIdle();
        a.Reset();
        return (a, s);
    }

    private static (PetAgent Agent, PetSimulation Sim) Free(double cx, double feet)
    {
        var sim = PhysicsStepTests.Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        sim.Place(cx, feet);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(3)), new Random(4));
        agent.PlanOverride = _ => LongIdle();
        agent.SetMovementMode(MovementMode.FreeRoam);
        sim.Place(cx, feet);
        agent.Reset();
        return (agent, sim);
    }

    private static void Run(PetAgent a, double seconds, Func<bool>? until = null)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            if (until?.Invoke() == true) return;
            a.Tick(Dt);
        }
    }

    [Fact]
    public void Peek_on_the_same_floor_walks_there_sits_facing_the_window_and_glances_now_and_then()
    {
        var (a, s) = Setup(PetAgentTests.Single(), 300, 1032);
        a.RequestVisit(new PropTarget(900, 1032, null), TimeSpan.FromSeconds(30), -1, "fidget_look").ShouldBeTrue();
        a.Visiting.ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.Walking);
        Run(a, 20, () => a.AtVisit);
        a.AtVisit.ShouldBeTrue();
        s.Cx.ShouldBeInRange(900 - PetAgent.HomeStandOffArt - 8, 900);
        a.View.Anim.ShouldBe("sit");
        a.View.FacingLeft.ShouldBeTrue();
        var anims = new HashSet<string>();
        for (var i = 0; i < (int)(20 / Dt); i++) { a.Tick(Dt); anims.Add(a.View.Anim); }
        anims.ShouldContain("fidget_look");
        anims.ShouldContain("sit");
        a.AtVisit.ShouldBeTrue();
        Run(a, 15);
        a.AtVisit.ShouldBeFalse(); // the 30 s sit ended; normal selection again
        a.Visiting.ShouldBeFalse();
    }

    [Fact]
    public void The_loop_wakes_for_every_glance_change_while_sitting()
    {
        var (a, _) = Setup(PetAgentTests.Single(), 300, 1032);
        a.RequestVisit(new PropTarget(500, 1032, null), TimeSpan.FromSeconds(60), 1, "fidget_look").ShouldBeTrue();
        Run(a, 20, () => a.AtVisit);
        a.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.VisitGlanceGapMaxSeconds);
    }

    [Fact]
    public void Peek_onto_a_low_window_top_hops_up_then_walks_to_the_spot()
    {
        var seg = new SurfaceSegment(42, 250, 650, 550);
        var (a, s) = Setup(TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces([seg]), 100, 600);
        a.RequestVisit(new PropTarget(450, 550, 42), TimeSpan.FromSeconds(30), 0, "fidget_look").ShouldBeTrue();
        Run(a, 20, () => a.AtVisit);
        a.AtVisit.ShouldBeTrue();
        s.SupportSurfaceId.ShouldBe(42L);
        s.FeetY.ShouldBe(550, 0.5);
    }

    [Fact]
    public void An_unreachable_spot_is_refused_so_the_caller_tries_the_next_one()
    {
        var high = new SurfaceSegment(42, 250, 650, 200);
        var (a, _) = Setup(TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces([high]), 100, 600);
        a.RequestVisit(new PropTarget(450, 200, 42), TimeSpan.FromSeconds(30), 0, "fidget_look").ShouldBeFalse();
        a.Visiting.ShouldBeFalse();
        a.RequestVisit(new PropTarget(450, 600, null), TimeSpan.FromSeconds(30), 0, "fidget_look").ShouldBeTrue();
    }

    [Fact]
    public void Whole_desktop_peek_walks_straight_to_the_corner_spot()
    {
        var (a, s) = Free(1500, 900);
        var spot = PeekPlanner.Candidates(new PxRect(400, 300, 1200, 900), 9, MovementMode.FreeRoam, Array.Empty<SurfaceSegment>(),
            new[] { new PxRect(0, 0, 1920, 1032) }, s.SizePx, s.BodyWidthPx)[0];
        a.RequestVisit(spot.Target, TimeSpan.FromSeconds(30), spot.Face, "fidget_look").ShouldBeTrue();
        Run(a, 30, () => a.AtVisit);
        a.AtVisit.ShouldBeTrue();
        Math.Abs(s.Cx - spot.Cx).ShouldBeLessThan(PetAgent.HomeStandOffArt * s.Scale + 2);
        s.FeetY.ShouldBe(spot.FeetY, 2);
        a.View.FacingLeft.ShouldBeFalse(); // faces the window on its right
    }

    [Fact]
    public void Only_a_calmly_resting_pet_accepts_a_peek_and_picking_it_up_ends_the_visit()
    {
        var (a, _) = Setup(PetAgentTests.Single(), 300, 1032);
        a.BeginNap().ShouldBeTrue();
        a.RequestVisit(new PropTarget(900, 1032, null), TimeSpan.FromSeconds(30), 0, "fidget_look").ShouldBeFalse();
        a.EndNap();
        Run(a, PetAgent.NapStretchSeconds + 0.2);
        a.RequestVisit(new PropTarget(900, 1032, null), TimeSpan.FromSeconds(30), 0, "fidget_look").ShouldBeTrue();
        a.Hold();
        a.Visiting.ShouldBeFalse();
    }

    [Fact]
    public void Cursor_glances_and_turns_do_not_break_a_peek_sit_or_a_reading_nap()
    {
        var (a, _) = Setup(PetAgentTests.Single(), 300, 1032);
        a.RequestVisit(new PropTarget(500, 1032, null), TimeSpan.FromSeconds(60), 1, "fidget_look").ShouldBeTrue();
        Run(a, 20, () => a.AtVisit);
        a.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();
        a.FaceToward(-1).ShouldBeFalse();
        a.SitFor(TimeSpan.FromSeconds(5)).ShouldBeFalse();
        a.AtVisit.ShouldBeTrue();

        var (b, _) = Setup(PetAgentTests.Single(), 700, 1032);
        b.NapHere(TimeSpan.FromMinutes(3)).ShouldBeTrue();
        b.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();
        b.FaceToward(b.View.FacingLeft ? 1 : -1).ShouldBeFalse();
        b.WorkNapping.ShouldBeTrue();
    }

    [Fact]
    public void Cancelling_a_visit_ends_the_sit()
    {
        var (a, _) = Setup(PetAgentTests.Single(), 300, 1032);
        a.RequestVisit(new PropTarget(400, 1032, null), TimeSpan.FromSeconds(60), 0, "fidget_look").ShouldBeTrue();
        Run(a, 10, () => a.AtVisit);
        a.AtVisit.ShouldBeTrue();
        a.CancelVisit();
        a.Tick(Dt);
        a.Visiting.ShouldBeFalse();
        a.AtVisit.ShouldBeFalse();
    }

    [Fact]
    public void Reading_nap_sleeps_in_place_and_a_burst_wakes_it_with_a_stretch()
    {
        var (a, s) = Setup(PetAgentTests.Single(), 700, 1032);
        var x = s.Cx;
        a.NapHere(TimeSpan.FromMinutes(3)).ShouldBeTrue();
        a.WorkNapping.ShouldBeTrue();
        a.View.Anim.ShouldBe("sleep");
        a.Activity.ShouldBe(PetActivity.None); // not the away nap and not the house
        Run(a, 60);
        a.WorkNapping.ShouldBeTrue();
        s.Cx.ShouldBe(x);
        a.EndWorkNap("fidget_stretch").ShouldBeTrue();
        a.View.Anim.ShouldBe("fidget_stretch");
        a.WorkNapping.ShouldBeFalse();
        a.EndWorkNap().ShouldBeFalse();
    }

    [Fact]
    public void Reading_nap_ends_by_itself_and_on_the_away_nap()
    {
        var (a, _) = Setup(PetAgentTests.Single(), 700, 1032);
        a.NapHere(TimeSpan.FromSeconds(20)).ShouldBeTrue();
        Run(a, 21);
        a.WorkNapping.ShouldBeFalse();

        a.NapHere(TimeSpan.FromMinutes(3)).ShouldBeTrue();
        a.BeginNap().ShouldBeTrue(); // the user went away: the away nap takes over, its return stretch wakes the pet
        a.WorkNapping.ShouldBeFalse();
        a.Activity.ShouldBe(PetActivity.Napping);
    }

    [Fact]
    public void Break_nudge_plays_a_yawn_then_a_stretch_then_carries_on()
    {
        var (a, _) = Setup(PetAgentTests.Single(), 700, 1032);
        a.PlayTwoClips("fidget_yawn", TimeSpan.FromSeconds(1.5), "fidget_stretch", TimeSpan.FromSeconds(1.5)).ShouldBeTrue();
        a.View.Anim.ShouldBe("fidget_yawn");
        Run(a, 1.6);
        a.View.Anim.ShouldBe("fidget_stretch");
        Run(a, 1.6);
        a.View.Anim.ShouldBe("idle");
        a.PlayTwoClips("not_a_clip", TimeSpan.FromSeconds(1), "idle", TimeSpan.FromSeconds(1)).ShouldBeFalse();
    }

    [Fact]
    public void Break_nudge_stops_a_walk_but_never_a_held_pet()
    {
        var (a, _) = Setup(PetAgentTests.Single(), 300, 1032);
        a.RequestVisit(new PropTarget(1500, 1032, null), TimeSpan.FromSeconds(30), 0, "fidget_look").ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.Walking);
        a.PlayTwoClips("fidget_yawn", TimeSpan.FromSeconds(1.5), "fidget_stretch", TimeSpan.FromSeconds(1.5)).ShouldBeTrue();
        a.Visiting.ShouldBeFalse();
        a.Hold();
        a.PlayTwoClips("fidget_yawn", TimeSpan.FromSeconds(1.5), "fidget_stretch", TimeSpan.FromSeconds(1.5)).ShouldBeFalse();
    }
}
