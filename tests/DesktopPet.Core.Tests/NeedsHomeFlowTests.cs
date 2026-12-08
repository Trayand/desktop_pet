using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

/// <summary>Plan 05-19: SetHome plus the energy bias leads a tired pet (and only a tired pet) to the house.</summary>
public class NeedsHomeFlowTests
{
    private const double Dt = 0.016;
    private const int Agents = 50;

    private static int CountSleepers(double energy)
    {
        var slept = 0;
        for (var seed = 1; seed <= Agents; seed++)
        {
            var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), seed, 500);
            agent.SetHome(new PropTarget(sim.Cx + 400, sim.FeetY, null));
            agent.SetBias(NeedsBias.From(new Needs(80, energy, 80), napping: false, foodAvailable: false, homeReachable: true));
            var entered = false;
            for (var i = 0; i < (int)(200 / Dt) && !entered; i++)
            {
                agent.Tick(Dt);
                if (agent.TakeEvent() == AgentEvent.SleepEntered) entered = true;
            }
            if (entered) slept++;
        }
        return slept;
    }

    [Fact]
    public void Tired_pet_reaches_the_house_and_sleeps()
    {
        CountSleepers(20).ShouldBeGreaterThanOrEqualTo((int)(Agents * 0.8));
    }

    [Fact]
    public void Rested_pet_does_not_go_home()
    {
        CountSleepers(80).ShouldBeLessThanOrEqualTo((int)(Agents * 0.05));
    }
}
