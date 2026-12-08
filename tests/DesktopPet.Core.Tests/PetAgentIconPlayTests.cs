using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PetAgentIconPlayTests
{
    private const double Dt = 0.016;

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));

    private static void Run(PetAgent agent, double seconds)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++) agent.Tick(Dt);
    }

    private static (PetAgent Agent, PetSimulation Sim) Grounded(double cx = 500)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, cx);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        return (agent, sim);
    }

    private static void ForcePlay(PetAgent agent)
    {
        var used = false;
        agent.PlanOverride = c =>
        {
            if (used || !c.Play.Available) return LongIdle();
            used = true;
            return new BehaviorPlan(Behavior.IconPlay, c.Play.Direction, c.Play.DistanceArt, TimeSpan.Zero, c.Play.ViaReach);
        };
        agent.Reset();
    }

    [Fact]
    public void Same_floor_target_is_offered_with_zero_standoff()
    {
        var (agent, sim) = Grounded();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        var play = agent.BuildContext().Play;
        play.Available.ShouldBeTrue();
        play.Direction.ShouldBe(1);
        play.ViaReach.ShouldBeFalse();
        play.DistanceArt.ShouldBe(300 / sim.Scale - PetAgent.PlayStandOffArt, 0.01);
    }

    [Fact]
    public void Other_floor_or_non_finite_or_null_is_unavailable()
    {
        var (agent, sim) = Grounded();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 300, sim.FeetY - 200, null));
        agent.BuildContext().Play.Available.ShouldBeFalse();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 300, sim.FeetY, 99));
        agent.BuildContext().Play.Available.ShouldBeFalse();
        agent.SetPlayTarget(new PropTarget(double.NaN, sim.FeetY, null));
        agent.BuildContext().Play.Available.ShouldBeFalse();
        agent.SetPlayTarget(null);
        agent.BuildContext().Play.Available.ShouldBeFalse();
    }

    [Fact]
    public void Airborne_is_unavailable()
    {
        var (agent, _) = PetAgentTests.Make(PetAgentTests.Single(), 2, 960, 400);
        agent.SetPlayTarget(new PropTarget(1200, 400, null));
        agent.BuildContext().Play.Available.ShouldBeFalse();
    }

    [Fact]
    public void Napping_and_held_are_unavailable()
    {
        var (agent, sim) = Grounded();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        agent.BeginNap().ShouldBeTrue();
        agent.BuildContext().Play.Available.ShouldBeFalse();

        var (held, hsim) = Grounded();
        held.SetPlayTarget(new PropTarget(hsim.Cx + 300, hsim.FeetY, null));
        held.Hold();
        held.BuildContext().Play.Available.ShouldBeFalse();
    }

    [Fact]
    public void Rest_only_mode_never_offers_play()
    {
        var sim = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
        sim.Place(500, 1032);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(3)), new Random(4), restOnly: true);
        agent.SetPlayTarget(new PropTarget(800, 1032, null));
        agent.BuildContext().Play.Available.ShouldBeFalse();
        for (var i = 0; i < 5000; i++)
        {
            agent.Tick(Dt);
            agent.TakeEvent().ShouldNotBe(AgentEvent.PlayArrived);
        }
    }

    [Fact]
    public void Play_plan_walks_then_raises_one_event_and_rests_idle()
    {
        var (agent, sim) = Grounded();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        ForcePlay(agent);
        agent.Phase.ShouldBe(AgentPhase.Walking);
        Run(agent, 8);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("idle");
        Math.Abs(800 - sim.Cx).ShouldBeLessThanOrEqualTo(6);
        agent.TakeEvent().ShouldBe(AgentEvent.PlayArrived);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
    }

    [Fact]
    public void Rest_after_arrival_is_capped_at_twenty_seconds()
    {
        var (agent, sim) = Grounded();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 100, sim.FeetY, null));
        ForcePlay(agent);
        Run(agent, 4);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.PlayRestSeconds);
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Walk, 1, 80, TimeSpan.FromSeconds(2));
        Run(agent, PetAgent.PlayRestSeconds + 1);
        agent.Phase.ShouldNotBe(AgentPhase.Resting);
    }

    [Fact]
    public void Target_cleared_mid_approach_ends_silently()
    {
        var (agent, sim) = Grounded();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 600, sim.FeetY, null));
        ForcePlay(agent);
        Run(agent, 1);
        agent.Phase.ShouldBe(AgentPhase.Walking);
        agent.SetPlayTarget(null);
        agent.Tick(Dt);
        agent.Phase.ShouldNotBe(AgentPhase.Walking);
        Run(agent, 20);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
    }

    [Fact]
    public void Cancel_by_hold_and_reset_clear_pending_approach()
    {
        var (agent, sim) = Grounded();
        agent.SetPlayTarget(new PropTarget(sim.Cx + 600, sim.FeetY, null));
        ForcePlay(agent);
        Run(agent, 1);
        agent.Hold();
        Run(agent, 20);
        agent.TakeEvent().ShouldBe(AgentEvent.None);

        var (a2, s2) = Grounded();
        a2.SetPlayTarget(new PropTarget(s2.Cx + 600, s2.FeetY, null));
        ForcePlay(a2);
        Run(a2, 1);
        a2.PlanOverride = _ => LongIdle();
        a2.Reset();
        Run(a2, 20);
        a2.TakeEvent().ShouldBe(AgentEvent.None);
        a2.Phase.ShouldBe(AgentPhase.Resting);
    }

    [Fact]
    public void Selector_never_returns_IconPlay_without_target()
    {
        var sel = new BehaviorSelector(new Random(5));
        var ctx = new SelectionContext(300, 300, 0, 0, true, null);
        for (var i = 0; i < 2000; i++) sel.Next(ctx).Kind.ShouldNotBe(Behavior.IconPlay);
    }

    [Fact]
    public void Selector_can_return_IconPlay_when_offered()
    {
        var sel = new BehaviorSelector(new Random(5));
        var ctx = new SelectionContext(300, 300, 0, 0, true, null, Play: new ApproachHint(true, 1, 250));
        var hit = false;
        for (var i = 0; i < 200 && !hit; i++)
        {
            var p = sel.Next(ctx);
            if (p.Kind == Behavior.IconPlay) { hit = true; p.Direction.ShouldBe(1); p.DistanceArt.ShouldBe(250); }
        }
        hit.ShouldBeTrue();
    }
}
