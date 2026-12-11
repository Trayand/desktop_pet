using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class HungerBowlTests
{
    private const double Dt = 0.016;
    private static readonly DateTimeOffset T0 = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_fed_cat_gets_hungry_after_about_an_hour_awake()
    {
        var t = new NeedsTracker(Needs.Initial, T0);
        t.Advance(T0.AddMinutes(55));
        t.Current.Hunger.ShouldBeGreaterThan(NeedsThresholds.Hungry);
        t.Advance(T0.AddMinutes(65));
        t.Current.Hunger.ShouldBeLessThan(NeedsThresholds.Hungry);
    }

    [Fact]
    public void Offline_and_napping_rates_are_unchanged()
    {
        NeedsRates.Default.Closed.ShouldBe(new NeedRate(-6, 15, -3));
        NeedsRates.Default.Napping.ShouldBe(new NeedRate(-6, 6, 0));
        NeedsRates.Default.Awake.Hunger.ShouldBe(-30);
    }

    private static (PetAgent Agent, PetSimulation Sim) Resting()
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        agent.Reset();
        return (agent, sim);
    }

    [Fact]
    public void A_hungry_cat_walks_to_the_empty_bowl_and_sits_facing_it()
    {
        var (agent, sim) = Resting();
        var bowl = new PropTarget(sim.Cx - 300, sim.FeetY, null);
        agent.SetBowlSpot(bowl);
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Walking);
        for (var i = 0; i < 2000 && !agent.WaitingByBowl; i++) agent.Tick(Dt);
        agent.WaitingByBowl.ShouldBeTrue();
        agent.View.Anim.ShouldBe("sit");
        agent.View.FacingLeft.ShouldBeTrue();
        Math.Abs(sim.Cx - bowl.Cx).ShouldBeLessThan((PetAgent.EatStandOffArt + 10) * sim.Scale);
    }

    [Fact]
    public void Food_in_the_bowl_ends_the_wait_and_is_eaten()
    {
        var (agent, sim) = Resting();
        agent.AnswersFood = true;
        var bowl = new PropTarget(sim.Cx + 200, sim.FeetY, null);
        agent.SetBowlSpot(bowl);
        for (var i = 0; i < 2000 && !agent.WaitingByBowl; i++) agent.Tick(Dt);
        agent.WaitingByBowl.ShouldBeTrue();
        agent.SetBowlSpot(null);
        agent.SetFood(bowl);
        var ate = false;
        for (var i = 0; i < 2000 && !ate; i++)
        {
            agent.Tick(Dt);
            if (agent.TakeEvent() == AgentEvent.EatCompleted) ate = true;
        }
        ate.ShouldBeTrue();
    }

    [Fact]
    public void Without_a_bowl_spot_nothing_changes()
    {
        var (agent, _) = Resting();
        agent.SetBowlSpot(null);
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.WaitingByBowl.ShouldBeFalse();
    }
}
