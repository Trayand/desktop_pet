using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class FoodAnswerTests
{
    private const double Dt = 0.016;

    private static (PetAgent Agent, PetSimulation Sim) Resting(bool answers = true)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.AnswersFood = answers;
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        agent.Reset();
        return (agent, sim);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(10)]
    public void Offered_food_is_run_to_at_once_at_any_hunger(double hunger)
    {
        var (agent, sim) = Resting();
        agent.SetBias(NeedsBias.From(new Needs(hunger, 70, 70), false, true, false));
        agent.SetFood(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Running);
        agent.View.Anim.ShouldBe("run");
    }

    [Fact]
    public void Eating_ends_with_one_event_and_a_happy_pose()
    {
        var (agent, sim) = Resting();
        agent.SetFood(new PropTarget(sim.Cx + 100, sim.FeetY, null));
        var events = 0;
        for (var i = 0; i < 2000 && events == 0; i++)
        {
            agent.Tick(Dt);
            if (agent.TakeEvent() == AgentEvent.EatCompleted) events++;
        }
        events.ShouldBe(1);
        agent.SetFood(null);
        agent.View.Anim.ShouldBe("happy");
        for (var i = 0; i < (int)(7.5 / Dt); i++) agent.Tick(Dt);
        agent.View.Anim.ShouldBe("happy");
        for (var i = 0; i < (int)(1.0 / Dt); i++) agent.Tick(Dt);
        agent.View.Anim.ShouldBe("idle");
    }

    [Fact]
    public void Without_the_opt_in_food_waits_for_selection()
    {
        var (agent, sim) = Resting(answers: false);
        agent.SetFood(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Resting);
    }
}
