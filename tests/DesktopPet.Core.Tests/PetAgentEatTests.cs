using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PetAgentEatTests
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

    private static SelectionContext Ctx(PetAgent agent) => agent.BuildContext();

    /// <summary>The next StartNext returns an Eat plan built from the offered food hint; later ones idle.</summary>
    private static void ForceEat(PetAgent agent)
    {
        var used = false;
        agent.PlanOverride = c =>
        {
            if (used) return LongIdle();
            used = true;
            return new BehaviorPlan(Behavior.Eat, c.Food.Direction, c.Food.DistanceArt, TimeSpan.FromSeconds(6), c.Food.ViaReach);
        };
        agent.Reset();
    }

    [Fact]
    public void SetFood_same_floor_is_offered_with_standoff_distance()
    {
        var (agent, sim) = Grounded();
        agent.SetFood(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        var food = Ctx(agent).Food;
        food.Available.ShouldBeTrue();
        food.Direction.ShouldBe(1);
        food.ViaReach.ShouldBeFalse();
        food.DistanceArt.ShouldBe(300 / sim.Scale - PetAgent.EatStandOffArt, 0.01);
    }

    [Fact]
    public void SetFood_on_other_floor_without_reachable_surface_is_unavailable()
    {
        var (agent, sim) = Grounded();
        agent.SetFood(new PropTarget(sim.Cx + 300, sim.FeetY - 200, null));
        Ctx(agent).Food.Available.ShouldBeFalse();
        agent.SetFood(new PropTarget(sim.Cx + 300, sim.FeetY, 99));
        Ctx(agent).Food.Available.ShouldBeFalse();
    }

    [Fact]
    public void SetFood_non_finite_or_null_is_unavailable()
    {
        var (agent, sim) = Grounded();
        agent.SetFood(new PropTarget(double.NaN, sim.FeetY, null));
        Ctx(agent).Food.Available.ShouldBeFalse();
        agent.SetFood(null);
        Ctx(agent).Food.Available.ShouldBeFalse();
    }

    [Fact]
    public void SetFood_on_reachable_higher_surface_is_via_reach()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces([new SurfaceSegment(42, 250, 650, 550)]);
        var (agent, _) = PetAgentTests.Make(world, 12, 100, 600);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        for (var i = 0; i < 400; i++) agent.Tick(Dt);
        agent.SetFood(new PropTarget(450, 550, 42));
        var food = Ctx(agent).Food;
        food.Available.ShouldBeTrue();
        food.ViaReach.ShouldBeTrue();
        food.Direction.ShouldBe(1);
    }

    [Fact]
    public void Eat_plan_walks_rests_with_eat_anim_and_raises_one_event()
    {
        var (agent, sim) = Grounded();
        agent.SetFood(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        ForceEat(agent);
        agent.Phase.ShouldBe(AgentPhase.Walking);
        agent.Activity.ShouldBe(PetActivity.None);
        Run(agent, 8);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("eat");
        agent.Activity.ShouldBe(PetActivity.Eating);
        Math.Abs(500 + 300 - sim.Cx).ShouldBeLessThanOrEqualTo(PetAgent.EatStandOffArt * sim.Scale + 4);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
        Run(agent, 6.5);
        agent.TakeEvent().ShouldBe(AgentEvent.EatCompleted);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
        agent.Activity.ShouldBe(PetActivity.None);
        agent.View.Anim.ShouldNotBe("eat");
    }

    [Fact]
    public void Eat_via_reach_hops_then_can_eat_as_plain_approach()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces([new SurfaceSegment(42, 250, 650, 550)]);
        var (agent, sim) = PetAgentTests.Make(world, 12, 100, 600);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        for (var i = 0; i < 400; i++) agent.Tick(Dt);
        agent.SetFood(new PropTarget(500, 550, 42));
        var step = 0;
        agent.PlanOverride = c => step++ switch
        {
            0 => new BehaviorPlan(Behavior.Eat, c.Food.Direction, c.Food.DistanceArt, TimeSpan.FromSeconds(6), c.Food.ViaReach),
            _ when c.Food.Available && !c.Food.ViaReach && step < 6
                => new BehaviorPlan(Behavior.Eat, c.Food.Direction, c.Food.DistanceArt, TimeSpan.FromSeconds(6)),
            _ => LongIdle(),
        };
        agent.Reset();
        var ate = false;
        for (var i = 0; i < 3000 && !ate; i++)
        {
            agent.Tick(Dt);
            if (agent.Activity == PetActivity.Eating) ate = true;
        }
        ate.ShouldBeTrue();
        sim.SupportSurfaceId.ShouldBe(42L);
    }

    [Fact]
    public void Food_cleared_mid_approach_ends_without_event()
    {
        var (agent, sim) = Grounded();
        agent.SetFood(new PropTarget(sim.Cx + 600, sim.FeetY, null));
        ForceEat(agent);
        Run(agent, 1);
        agent.Phase.ShouldBe(AgentPhase.Walking);
        agent.SetFood(null);
        agent.Tick(Dt);
        agent.Phase.ShouldNotBe(AgentPhase.Walking);
        Run(agent, 20);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
        agent.Activity.ShouldBe(PetActivity.None);
    }

    [Fact]
    public void Hold_mid_approach_cancels_without_event()
    {
        var (agent, sim) = Grounded();
        agent.SetFood(new PropTarget(sim.Cx + 600, sim.FeetY, null));
        ForceEat(agent);
        Run(agent, 1);
        agent.Hold();
        agent.Phase.ShouldBe(AgentPhase.Held);
        Run(agent, 20);
        agent.Phase.ShouldBe(AgentPhase.Held);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
    }

    [Fact]
    public void Hold_mid_eat_cancels_without_event()
    {
        var (agent, sim) = Grounded();
        agent.SetFood(new PropTarget(sim.Cx + 100, sim.FeetY, null));
        ForceEat(agent);
        Run(agent, 4);
        agent.Activity.ShouldBe(PetActivity.Eating);
        agent.Hold();
        agent.Activity.ShouldBe(PetActivity.None);
        Run(agent, 10);
        agent.TakeEvent().ShouldBe(AgentEvent.None);
    }

    [Fact]
    public void Food_not_offered_in_rest_only_mode()
    {
        var sim = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
        sim.Place(500, 1032);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(3)), new Random(4), restOnly: true);
        agent.SetFood(new PropTarget(800, 1032, null));
        agent.BuildContext().Food.Available.ShouldBeFalse();
        for (var i = 0; i < 20000; i++)
        {
            agent.Tick(Dt);
            agent.Activity.ShouldBe(PetActivity.None);
        }
    }
}
