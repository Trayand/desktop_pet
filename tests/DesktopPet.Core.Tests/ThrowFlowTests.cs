using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

/// <summary>End-to-end throw pipeline: cursor samples -> ThrowEstimator -> ReleaseResolver -> PetAgent -> PetSimulation.</summary>
public class ThrowFlowTests
{
    private const double Dt = 0.016;
    private const int W = 48, S = 64;

    private static WorldGeometry Single() => TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));

    private sealed class Trace
    {
        public SimEvents All;
        public int Bounces;
        public readonly HashSet<AgentPhase> Phases = new();
        public string? StunAnim;
        public double MaxVy;
        public double StunSeconds;
    }

    private static (PetAgent Agent, PetSimulation Sim) Held(WorldGeometry w, double cx, double feet, double scale = 1)
    {
        var sim = PhysicsStepTests.Sim(w, scale);
        sim.Place(cx, feet);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(7)), new Random(8));
        agent.Hold();
        sim.SetHeldFeet(cx, feet);
        return (agent, sim);
    }

    private static Trace Run(PetAgent agent, PetSimulation sim, double seconds, Func<bool>? stopWhen = null)
    {
        var t = new Trace();
        var steps = (int)(seconds / Dt);
        var stunTicks = 0;
        for (var i = 0; i < steps; i++)
        {
            agent.Tick(Dt);
            t.All |= agent.LastEvents;
            if ((agent.LastEvents & SimEvents.Bounced) != 0) t.Bounces++;
            t.Phases.Add(agent.Phase);
            if (agent.Phase == AgentPhase.Stunned)
            {
                t.StunAnim = agent.View.Anim;
                stunTicks++;
            }
            t.MaxVy = Math.Max(t.MaxVy, sim.Vy);
            sim.World.CoversBody(sim.Cx, sim.FeetY, sim.BodyWidthPx, sim.SizePx).ShouldBeTrue($"uncovered at step {i}");
            if (stopWhen?.Invoke() == true) break;
        }
        t.StunSeconds = stunTicks * Dt;
        return t;
    }

    private static ThrowEstimator Samples(int count, int dxPerSample, int dyPerSample, int x0, int y0)
    {
        var est = new ThrowEstimator(1000);
        for (var i = 0; i < count; i++)
            est.Add(i * 10L, new PxPoint(x0 + i * dxPerSample, y0 + i * dyPerSample));
        return est;
    }

    [Fact]
    public void Flick_right_flies_bounces_at_most_four_times_and_lands_stunned()
    {
        var (agent, sim) = Held(Single(), 400, 600);
        var est = Samples(8, 12, 0, 300, 600).Estimate(75, 1);
        est.IsThrow.ShouldBeTrue();
        est.VxArt.ShouldBe(1200, 1);

        var d = ReleaseResolver.Resolve(sim.World, sim.Cx, sim.FeetY, W, S, est);
        d.Kind.ShouldBe(ReleaseKind.Fall);
        agent.Release(d.VxArt, d.VyArt, d.Thrown);

        var t = Run(agent, sim, 8);
        t.Bounces.ShouldBeInRange(1, 4);
        t.All.HasFlag(SimEvents.Landed).ShouldBeTrue();
        t.Phases.ShouldContain(AgentPhase.Stunned);
        t.StunAnim.ShouldBe("idle");
        t.StunSeconds.ShouldBeInRange(0.4, 0.7);
        sim.State.ShouldBe(MotionState.Grounded);
        sim.FeetY.ShouldBe(1032);
        agent.Phase.ShouldNotBe(AgentPhase.Stunned);
        agent.Phase.ShouldNotBe(AgentPhase.Falling);
    }

    [Fact]
    public void Slow_release_is_a_straight_drop()
    {
        var (agent, sim) = Held(Single(), 400, 600);
        var est = Samples(8, 1, 0, 300, 600).Estimate(75, 1); // ~14 px/s
        est.IsThrow.ShouldBeFalse();
        var d = ReleaseResolver.Resolve(sim.World, sim.Cx, sim.FeetY, W, S, est);
        d.Thrown.ShouldBeFalse();
        agent.Release(d.VxArt, d.VyArt, d.Thrown);

        var cx0 = sim.Cx;
        var t = Run(agent, sim, 5, () => agent.Phase == AgentPhase.Stunned);
        Math.Abs(sim.Cx - cx0).ShouldBeLessThan(1);
        t.All.HasFlag(SimEvents.Landed).ShouldBeTrue();
        t.Phases.ShouldContain(AgentPhase.Stunned);
    }

    [Fact]
    public void Stale_release_is_a_drop()
    {
        var samples = Samples(8, 12, 0, 300, 600);
        samples.Estimate(70 + 60, 1).IsThrow.ShouldBeFalse();
    }

    [Fact]
    public void Edge_throw_at_mid_height_grabs_the_wall_then_detaches_and_lands()
    {
        var (agent, sim) = Held(Single(), 1700, 500);
        agent.Release(600, 0, true);

        var t = Run(agent, sim, 1.5, () => agent.Phase == AgentPhase.Clinging);
        t.All.HasFlag(SimEvents.WallGrabbed).ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Clinging);
        sim.State.ShouldBe(MotionState.Climbing);

        var t2 = Run(agent, sim, 15, () => agent.Phase == AgentPhase.Stunned);
        t2.Phases.ShouldContain(AgentPhase.Falling);
        t2.Phases.ShouldContain(AgentPhase.Stunned);
        t2.All.HasFlag(SimEvents.Landed).ShouldBeTrue();
    }

    [Fact]
    public void Slow_edge_throw_bounces_off_the_wall()
    {
        var (agent, sim) = Held(Single(), 1700, 500);
        agent.Release(250, 0, true);

        double vxBefore = 0;
        var hit = false;
        for (var i = 0; i < 400 && !hit; i++)
        {
            vxBefore = sim.Vx;
            agent.Tick(Dt);
            hit = (agent.LastEvents & SimEvents.HitWall) != 0;
            (agent.LastEvents & SimEvents.WallGrabbed).ShouldBe(SimEvents.None);
        }
        hit.ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Falling);
        sim.Vx.ShouldBe(-vxBefore * PhysicsTuning.Default.WallRestitution, 0.001);
    }

    [Fact]
    public void Max_speed_upward_throw_stays_in_the_world_within_terminal_speed()
    {
        var (agent, sim) = Held(Single(), 400, 1032);
        var est = Samples(8, 0, -15, 400, 1000).Estimate(75, 1);
        est.IsThrow.ShouldBeTrue();
        est.VyArt.ShouldBeLessThan(-1400);
        agent.Release(est.VxArt, est.VyArt, true);

        var t = Run(agent, sim, 12);
        t.MaxVy.ShouldBeLessThanOrEqualTo(PhysicsTuning.Default.TerminalVyArt + 1e-6);
        t.Bounces.ShouldBeLessThanOrEqualTo(4);
        t.All.HasFlag(SimEvents.Landed).ShouldBeTrue();
        sim.State.ShouldBe(MotionState.Grounded);
    }

    [Fact]
    public void Scale_two_gives_the_same_art_velocity()
    {
        var one = Samples(8, 12, 0, 300, 600).Estimate(75, 1);
        var two = Samples(8, 24, 0, 600, 1200).Estimate(75, 2);
        two.IsThrow.ShouldBeTrue();
        two.VxArt.ShouldBe(one.VxArt, one.VxArt * 0.01);

        var w = TestLayouts.Wg(new PxRect(0, 0, 3840, 2064));
        var (agent, sim) = Held(w, 800, 1200, 2);
        agent.Release(two.VxArt, two.VyArt, true);
        Run(agent, sim, 10);
        sim.State.ShouldBe(MotionState.Grounded);
    }
}
