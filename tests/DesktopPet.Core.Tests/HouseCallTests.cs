using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class HouseCallTests
{
    private const double Dt = 0.016;
    private static readonly DateTimeOffset T0 = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private static (PetAgent Agent, PetSimulation Sim) Resting()
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        agent.Reset();
        return (agent, sim);
    }

    [Fact]
    public void A_called_pet_runs_to_the_house_and_enters_for_the_requested_nap()
    {
        var (agent, sim) = Resting();
        agent.SetHome(new PropTarget(sim.Cx + 300, sim.FeetY, null));
        agent.RequestHome(TimeSpan.FromMinutes(60), run: true);
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Running);
        agent.HeadingHome.ShouldBeTrue();
        for (var i = 0; i < 1000 && agent.Activity != PetActivity.SleepingInHouse; i++) agent.Tick(Dt);
        agent.Activity.ShouldBe(PetActivity.SleepingInHouse);
        agent.TakeEvent().ShouldBe(AgentEvent.SleepEntered);
        agent.HeadingHome.ShouldBeFalse();
        agent.HouseNapLength.ShouldBe(TimeSpan.FromMinutes(60));
    }

    [Fact]
    public void Waking_after_a_call_allows_a_stretch_pose()
    {
        var (agent, sim) = Resting();
        agent.SetHome(new PropTarget(sim.Cx + 100, sim.FeetY, null));
        agent.RequestHome(TimeSpan.FromMinutes(60), run: true);
        for (var i = 0; i < 1000 && agent.Activity != PetActivity.SleepingInHouse; i++) agent.Tick(Dt);
        agent.Wake().ShouldBeTrue();
        agent.Stun(TimeSpan.FromSeconds(PetAgent.NapStretchSeconds), "fidget_stretch").ShouldBeTrue();
        agent.View.Anim.ShouldBe("fidget_stretch");
    }

    [Fact]
    public void A_request_without_a_reachable_house_lapses()
    {
        var (agent, _) = Resting();
        agent.RequestHome(TimeSpan.FromMinutes(1), run: true);
        for (var i = 0; i < (int)((PetAgent.HomeRequestSeconds + 1) / Dt); i++) agent.Tick(Dt);
        agent.HeadingHome.ShouldBeFalse();
    }

    [Fact]
    public void Picking_the_pet_up_cancels_the_request()
    {
        var (agent, _) = Resting();
        agent.RequestHome(TimeSpan.FromMinutes(1), run: true);
        agent.Hold();
        agent.HeadingHome.ShouldBeFalse();
    }

    [Fact]
    public void A_timed_nap_ignores_high_energy_and_wakes_on_its_own_timer()
    {
        var tracker = new NeedsTracker(new Needs(80, 100, 80), T0);
        tracker.BeginSleep(T0, TimeSpan.FromSeconds(60));
        tracker.Advance(T0.AddSeconds(30));
        tracker.SleepWakeDue.ShouldBeFalse();
        tracker.UntilSleepWake().ShouldBe(TimeSpan.FromSeconds(30));
        tracker.Advance(T0.AddSeconds(60));
        tracker.SleepWakeDue.ShouldBeTrue();
    }

    [Fact]
    public void A_tired_sleep_still_wakes_on_energy()
    {
        var tracker = new NeedsTracker(new Needs(80, 89.9, 80), T0);
        tracker.BeginSleep(T0);
        tracker.Advance(T0.AddSeconds(60));
        tracker.SleepWakeDue.ShouldBeTrue();
    }
}
