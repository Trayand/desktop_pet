using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PetAgentSleepTests
{
    private const double Dt = 0.016;

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));

    private static void Run(PetAgent agent, double seconds)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++) agent.Tick(Dt);
    }

    private static (PetAgent Agent, PetSimulation Sim) Sleeping(double homeDx = 300)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        agent.SetHome(new PropTarget(sim.Cx + homeDx, sim.FeetY, null));
        var used = false;
        agent.PlanOverride = c =>
        {
            if (used) return LongIdle();
            used = true;
            return new BehaviorPlan(Behavior.GoHome, c.Home.Direction, c.Home.DistanceArt, TimeSpan.Zero, c.Home.ViaReach);
        };
        agent.Reset();
        Run(agent, 15);
        return (agent, sim);
    }

    [Fact]
    public void GoHome_walks_then_sleeps_in_house_with_one_event_and_no_timer()
    {
        var (agent, sim) = Sleeping();
        agent.Activity.ShouldBe(PetActivity.SleepingInHouse);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.UntilBehaviourEnd.ShouldBeNull();
        Math.Abs(800 - sim.Cx).ShouldBeLessThanOrEqualTo(PetAgent.HomeStandOffArt * sim.Scale + 4);
        agent.TakeEvent().ShouldBe(AgentEvent.SleepEntered);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
    }

    [Fact]
    public void Two_hours_of_sleep_changes_nothing()
    {
        var (agent, _) = Sleeping();
        agent.TakeEvent();
        for (var i = 0; i < 7200 / 0.5; i++) agent.Tick(0.5);
        agent.Activity.ShouldBe(PetActivity.SleepingInHouse);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.UntilBehaviourEnd.ShouldBeNull();
        agent.TakeEvent().ShouldBe(AgentEvent.None);
    }

    [Fact]
    public void Wake_stuns_half_second_then_resumes_and_raises_Woke()
    {
        var (agent, _) = Sleeping();
        agent.TakeEvent();
        agent.Wake().ShouldBeTrue();
        agent.Activity.ShouldBe(PetActivity.None);
        agent.TakeEvent().ShouldBe(AgentEvent.Woke);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        agent.View.Anim.ShouldBe("idle");
        Run(agent, 0.4);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 0.3);
        agent.Phase.ShouldNotBe(AgentPhase.Stunned);
    }

    [Fact]
    public void Wake_surprised_stuns_longer()
    {
        var (agent, _) = Sleeping();
        agent.Wake(surprised: true).ShouldBeTrue();
        Run(agent, 1.2);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 0.5);
        agent.Phase.ShouldNotBe(AgentPhase.Stunned);
    }

    [Fact]
    public void Wake_when_not_sleeping_is_refused_without_event()
    {
        var (agent, _) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        agent.Wake().ShouldBeFalse();
        agent.TakeEvent().ShouldBe(AgentEvent.None);
    }

    [Fact]
    public void Hold_while_sleeping_works_and_raises_no_Woke()
    {
        var (agent, _) = Sleeping();
        agent.TakeEvent();
        agent.Hold();
        agent.Phase.ShouldBe(AgentPhase.Held);
        agent.Activity.ShouldBe(PetActivity.None);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
        agent.Wake().ShouldBeFalse();
    }

    [Fact]
    public void Home_cleared_mid_approach_ends_without_SleepEntered()
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        agent.SetHome(new PropTarget(sim.Cx + 600, sim.FeetY, null));
        var used = false;
        agent.PlanOverride = c =>
        {
            if (used) return LongIdle();
            used = true;
            return new BehaviorPlan(Behavior.GoHome, c.Home.Direction, c.Home.DistanceArt, TimeSpan.Zero);
        };
        agent.Reset();
        Run(agent, 1);
        agent.Phase.ShouldBe(AgentPhase.Walking);
        agent.SetHome(null);
        Run(agent, 20);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
        agent.Activity.ShouldBe(PetActivity.None);
    }

    [Fact]
    public void Home_on_reachable_higher_surface_hops_first_then_sleeps()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces([new SurfaceSegment(42, 250, 650, 550)]);
        var (agent, sim) = PetAgentTests.Make(world, 12, 100, 600);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        for (var i = 0; i < 400; i++) agent.Tick(Dt);
        agent.SetHome(new PropTarget(500, 550, 42));
        agent.BuildContext().Home.ViaReach.ShouldBeTrue();
        var step = 0;
        agent.PlanOverride = c => step++ switch
        {
            0 => new BehaviorPlan(Behavior.GoHome, c.Home.Direction, c.Home.DistanceArt, TimeSpan.Zero, c.Home.ViaReach),
            _ when c.Home.Available && !c.Home.ViaReach && step < 6
                => new BehaviorPlan(Behavior.GoHome, c.Home.Direction, c.Home.DistanceArt, TimeSpan.Zero),
            _ => LongIdle(),
        };
        agent.Reset();
        Run(agent, 30);
        agent.Activity.ShouldBe(PetActivity.SleepingInHouse);
        sim.SupportSurfaceId.ShouldBe(42L);
    }

    // ----- B5 -----

    [Fact]
    public void GoHome_share_matches_weight_table()
    {
        var bias = NeedsBias.Neutral with { GoHomeWeight = 100 };
        var ctx = new SelectionContext(300, 300, 0, 0, false, null, 0, 0, bias, default,
            new ApproachHint(true, 1, 200), default, 0);
        var sel = new BehaviorSelector(new Random(11));
        const int draws = 4000;
        var n = 0;
        for (var i = 0; i < draws; i++) if (sel.Next(ctx).Kind == Behavior.GoHome) n++;
        // Others in this context: idle, walk, run, sit, jump (sleep not allowed; no climb, reach, eat, chase, look).
        const double others = BehaviorSelector.WeightIdle + BehaviorSelector.WeightWalk + BehaviorSelector.WeightRun
            + BehaviorSelector.WeightSit + BehaviorSelector.WeightJump;
        ((double)n / draws).ShouldBe(100 / (100 + others), 0.03);
    }

    [Fact]
    public void Fresh_agents_reach_sleep_within_twenty_cycles_or_600_seconds()
    {
        var ok = 0;
        for (var seed = 1; seed <= 50; seed++)
        {
            var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), seed, 500);
            agent.SetBias(NeedsBias.Neutral with { GoHomeWeight = 100 });
            agent.SetHome(new PropTarget(900, sim.FeetY, null));
            var cycles = 0;
            var selector = new BehaviorSelector(new Random(seed * 7919));
            agent.PlanOverride = c =>
            {
                cycles++;
                return selector.Next(c);
            };
            agent.Reset();
            var t = 0.0;
            var slept = false;
            while (t < 600 && cycles <= 20 && !slept)
            {
                agent.Tick(Dt);
                t += Dt;
                slept = agent.TakeEvent() == AgentEvent.SleepEntered;
            }
            if (slept) ok++;
        }
        ok.ShouldBeGreaterThanOrEqualTo(48);
    }
}
