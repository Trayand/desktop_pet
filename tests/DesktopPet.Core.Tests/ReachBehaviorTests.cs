using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ReachBehaviorTests
{
    private const double Dt = 0.016;

    private static WorldGeometry Floor600(params SurfaceSegment[] segs) =>
        TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces(segs);

    private static BehaviorPlan IdlePlan() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(3));

    /// <summary>Forces the next decision to Behavior.Reach through the test seam (no lucky seed).
    /// Returns the context the selector would have seen so the caller can assert reach was offered.</summary>
    private static SelectionContext ForceReach(PetAgent agent, PetSimulation sim)
    {
        for (var i = 0; i < 4000 && sim.State != MotionState.Grounded; i++) agent.Tick(Dt);
        sim.State.ShouldBe(MotionState.Grounded);
        SelectionContext seen = default;
        var called = false;
        agent.PlanOverride = c =>
        {
            agent.PlanOverride = null;
            seen = c;
            called = true;
            return new BehaviorPlan(Behavior.Reach, c.ReachDirection, c.ReachApproachArt, TimeSpan.Zero);
        };
        agent.Reset();
        called.ShouldBeTrue();
        return seen;
    }

    // ----- selector -----

    private static SelectionContext Ctx(int reachDir = 0, double approach = 0) =>
        new(300, 300, 0, 0, true, null, reachDir, approach);

    [Fact]
    public void Selector_never_reaches_without_reach_direction()
    {
        var sel = new BehaviorSelector(new Random(1));
        for (var i = 0; i < 3000; i++) sel.Next(Ctx()).Kind.ShouldNotBe(Behavior.Reach);
    }

    [Fact]
    public void Selector_reach_frequency_and_plan()
    {
        var sel = new BehaviorSelector(new Random(7));
        var n = 0;
        const int draws = 6000;
        for (var i = 0; i < draws; i++)
        {
            var p = sel.Next(Ctx(1, 120));
            if (p.Kind != Behavior.Reach) continue;
            n++;
            p.Direction.ShouldBe(1);
            p.DistanceArt.ShouldBe(120);
        }
        const double expected = BehaviorSelector.WeightReach / (100 + BehaviorSelector.WeightReach);
        ((double)n / draws).ShouldBe(expected, 0.02);
    }

    // ----- agent -----

    [Fact]
    public void Agent_reachable_window_top_is_reached_after_forced_reach()
    {
        var seg = new SurfaceSegment(42, 250, 650, 550);
        var (agent, sim) = PetAgentTests.Make(Floor600(seg), 3, 100, 600);
        var ctx = ForceReach(agent, sim);

        // Reach was chosen (offered by the context, planned as a pending approach walk) before any landing is checked.
        ctx.ReachDirection.ShouldBe(1);
        agent.ReachPending.ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Walking);

        long? landedOn = null;
        for (var i = 0; i < 4000 && landedOn is null; i++)
        {
            agent.Tick(Dt);
            if (sim.State == MotionState.Grounded && sim.SupportSurfaceId is long id) landedOn = id;
        }
        landedOn.ShouldBe(42L);
    }

    [Fact]
    public void Agent_not_reachable_too_high()
    {
        var seg = new SurfaceSegment(42, 250, 650, 480);
        var (agent, sim) = PetAgentTests.Make(Floor600(seg), 4, 100, 600);
        agent.BuildContext().ReachDirection.ShouldBe(0);
        for (var i = 0; i < 4000; i++)
        {
            agent.Tick(Dt);
            sim.SupportSurfaceId.ShouldNotBe(42L);
            agent.ReachPending.ShouldBeFalse();
        }
    }

    [Fact]
    public void Never_reach_from_climb()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 700, 452)).WithSurfaces([new SurfaceSegment(8, 100, 300, 402)]);
        var climbTicks = 0;
        for (var seed = 1; seed <= 4; seed++)
        {
            var (agent, sim) = PetAgentTests.Make(world, seed, 350, 452);
            var prev = agent.Phase;
            for (var i = 0; i < 4000; i++)
            {
                agent.Tick(Dt);
                var ph = agent.Phase;
                if (ph is AgentPhase.ClimbApproach or AgentPhase.Clinging)
                {
                    climbTicks++;
                    agent.ReachPending.ShouldBeFalse();
                    agent.BuildContext().ReachDirection.ShouldBe(0);
                }
                if (ph == AgentPhase.Jumping && prev is AgentPhase.ClimbApproach or AgentPhase.Clinging)
                    Assert.Fail("jump started directly from a climb phase");
                prev = ph;
            }
        }
        climbTicks.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Context_has_no_reach_in_climb_phases()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 700, 452)).WithSurfaces([new SurfaceSegment(8, 100, 300, 402)]);
        var found = false;
        for (var seed = 1; seed <= 8 && !found; seed++)
        {
            var (agent, _) = PetAgentTests.Make(world, seed, 350, 452);
            for (var i = 0; i < 4000 && !found; i++)
            {
                agent.Tick(Dt);
                if (agent.Phase is AgentPhase.ClimbApproach or AgentPhase.Clinging)
                {
                    agent.BuildContext().ReachDirection.ShouldBe(0);
                    found = true;
                }
            }
        }
        found.ShouldBeTrue();
    }

    [Fact]
    public void RestOnly_never_walks_or_jumps()
    {
        var sim = PhysicsStepTests.Sim(Floor600(new SurfaceSegment(42, 250, 650, 550)));
        sim.Place(100, 600);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(5)), new Random(6), restOnly: true);
        for (var i = 0; i < 2000; i++)
        {
            agent.Tick(Dt);
            agent.Phase.ShouldNotBe(AgentPhase.Jumping);
            agent.Phase.ShouldNotBe(AgentPhase.Walking);
            agent.BuildContext().ReachDirection.ShouldBe(0);
        }
    }

    [Fact]
    public void Frozen_and_held_cancel_pending_reach()
    {
        var world = Floor600(new SurfaceSegment(42, 250, 650, 550));
        var (agent, sim) = PetAgentTests.Make(world, 9, 100, 600);
        ForceReach(agent, sim);
        agent.ReachPending.ShouldBeTrue();
        agent.SetFrozen(true);
        agent.ReachPending.ShouldBeFalse();
        agent.BuildContext().ReachDirection.ShouldBe(0);
        agent.PlanOverride = _ => IdlePlan();
        agent.SetFrozen(false);
        agent.ReachPending.ShouldBeFalse();
        agent.PlanOverride = null;

        var (a2, s2) = PetAgentTests.Make(world, 10, 100, 600);
        ForceReach(a2, s2);
        a2.ReachPending.ShouldBeTrue();
        a2.Hold();
        a2.ReachPending.ShouldBeFalse();
        a2.BuildContext().ReachDirection.ShouldBe(0);
        for (var i = 0; i < 100; i++) a2.Tick(Dt);
        a2.Phase.ShouldBe(AgentPhase.Held);
    }

    [Fact]
    public void Wall_hit_during_approach_cancels_the_jump()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 200, 600)).WithSurfaces([new SurfaceSegment(42, 20, 180, 550)]);
        var (agent, sim) = PetAgentTests.Make(world, 11, 100, 600);
        for (var i = 0; i < 4000 && sim.State != MotionState.Grounded; i++) agent.Tick(Dt);
        // Forced reach with an approach far beyond the wall: the walk must stop at the wall without jumping.
        agent.PlanOverride = _ =>
        {
            agent.PlanOverride = _ => IdlePlan();
            return new BehaviorPlan(Behavior.Reach, 1, 500, TimeSpan.Zero);
        };
        agent.Reset();
        agent.ReachPending.ShouldBeTrue();
        var jumped = false;
        for (var i = 0; i < 600; i++)
        {
            agent.Tick(Dt);
            if (agent.Phase == AgentPhase.Jumping) jumped = true;
        }
        jumped.ShouldBeFalse();
        agent.ReachPending.ShouldBeFalse();
        agent.Phase.ShouldBe(AgentPhase.Resting);
    }

    [Fact]
    public void Lost_footing_during_approach_clears_pending()
    {
        var (agent, sim) = PetAgentTests.Make(Floor600(new SurfaceSegment(42, 250, 650, 550)), 12, 100, 600);
        ForceReach(agent, sim);
        agent.ReachPending.ShouldBeTrue();
        sim.SetWorld(TestLayouts.Wg(new PxRect(0, 0, 1920, 900)));
        agent.PlanOverride = _ => IdlePlan();
        agent.Tick(Dt);
        agent.ReachPending.ShouldBeFalse();
        agent.Phase.ShouldBe(AgentPhase.Falling);
    }

    [Fact]
    public void Window_to_window_hop()
    {
        var a = new SurfaceSegment(1, 200, 600, 560);
        var b = new SurfaceSegment(2, 400, 900, 520);
        var (agent, sim) = PetAgentTests.Make(Floor600(a, b), 13, 250, 560);
        sim.SupportSurfaceId.ShouldBe(1L);
        var ctx = ForceReach(agent, sim);
        ctx.ReachDirection.ShouldBe(1);
        agent.ReachPending.ShouldBeTrue();
        long? landedOn = null;
        for (var i = 0; i < 4000 && landedOn != 2L; i++)
        {
            agent.Tick(Dt);
            if (sim.State == MotionState.Grounded) landedOn = sim.SupportSurfaceId;
            if (landedOn == 2L) break;
        }
        landedOn.ShouldBe(2L);
    }
}
